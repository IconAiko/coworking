using BookingsService.Data;
using BookingsService.Models;
using BookingsService.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace BookingsService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client,Administrator")]
public class BookingsController : ControllerBase
{
    private readonly BookingsDbContext _context;
    private readonly BookingValidationService _validationService;
    private readonly BookingStatusService _statusService;
    private readonly BusinessClock _clock;
    private readonly GatewayUsersService _usersService;

    public BookingsController(
        BookingsDbContext context,
        BookingValidationService validation,
        BookingStatusService statuses,
        BusinessClock clock,
        GatewayUsersService usersService)
    {
        _context = context;
        _validationService = validation;
        _statusService = statuses;
        _clock = clock;
        _usersService = usersService;
    }

    // GET: api/bookings - все бронирования с фильтрами
    [HttpGet]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> GetAll(
        [FromQuery] BookingFilterRequest filter,
        CancellationToken cancellationToken)
    {
        if (filter.ClientId <= 0 || filter.ResourceId <= 0)
            return BadRequest("Некорректный ID клиента или ресурса");

        if (filter.Status != null && !BookingStatuses.All.Contains(filter.Status))
            return BadRequest("Неизвестный статус бронирования");

        if (filter.From?.Kind is DateTimeKind.Local or DateTimeKind.Utc ||
            filter.To?.Kind is DateTimeKind.Local or DateTimeKind.Utc ||
            (filter.From.HasValue && filter.To.HasValue && filter.From >= filter.To))
        {
            return BadRequest("Укажите корректный период в местном времени коворкинга");
        }

        await _statusService.RefreshAsync(cancellationToken);

        var query = _context.Bookings.AsNoTracking();

        if (filter.ClientId.HasValue)
            query = query.Where(b => b.ClientId == filter.ClientId.Value);

        if (filter.ResourceId.HasValue)
            query = query.Where(b => b.ResourceId == filter.ResourceId.Value);

        if (filter.Status != null)
            query = query.Where(b => b.Status == filter.Status);

        if (filter.From.HasValue)
            query = query.Where(b => b.EndTime > filter.From.Value);

        if (filter.To.HasValue)
            query = query.Where(b => b.StartTime < filter.To.Value);

        var sortedQuery = query
            .OrderByDescending(b => b.StartTime)
            .ThenBy(b => b.Id);

        var bookings = await SelectBookingResponse(sortedQuery)
            .ToListAsync(cancellationToken);

        var usersError = await FillClientNamesAsync(bookings, cancellationToken);
        if (usersError != null)
            return StatusCode(usersError.StatusCode, usersError.Message);

        return Ok(bookings);
    }

    // GET: api/bookings/1 - конкретное бронирование
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        await _statusService.RefreshAsync(cancellationToken);

        var query = _context.Bookings
            .AsNoTracking()
            .Where(b => b.Id == id);

        var booking = await SelectBookingResponse(query)
            .FirstOrDefaultAsync(cancellationToken);

        if (booking == null)
            return NotFound("Бронирование не найдено");

        if (!CanAccessClient(booking.ClientId))
            return Forbid();

        var usersError = await FillClientNamesAsync(new List<BookingResponse> { booking }, cancellationToken);
        if (usersError != null)
            return StatusCode(usersError.StatusCode, usersError.Message);

        return Ok(booking);
    }

    // GET: api/bookings/client/1 - бронирования клиента
    [HttpGet("client/{clientId:long}")]
    public async Task<IActionResult> GetByClient(
        long clientId,
        CancellationToken cancellationToken)
    {
        if (clientId <= 0)
            return BadRequest("Некорректный ID клиента");

        if (!CanAccessClient(clientId))
            return Forbid();

        var clientResult = await _usersService.GetClientAsync(clientId, cancellationToken);
        if (clientResult.Error != null)
            return StatusCode(clientResult.Error.StatusCode, clientResult.Error.Message);

        await _statusService.RefreshAsync(cancellationToken);

        var query = _context.Bookings
            .AsNoTracking()
            .Where(b => b.ClientId == clientId)
            .OrderByDescending(b => b.StartTime)
            .ThenBy(b => b.Id);

        var bookings = await SelectBookingResponse(query)
            .ToListAsync(cancellationToken);

        foreach (var booking in bookings)
            booking.ClientName = clientResult.Client!.FullName;

        return Ok(bookings);
    }

    // GET: api/bookings/resource/1/schedule - расписание ресурса на день
    [HttpGet("resource/{resourceId:long}/schedule")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> GetResourceSchedule(
        long resourceId,
        [FromQuery] DateTime date,
        [FromQuery] bool includeCancelled = false,
        CancellationToken cancellationToken = default)
    {
        if (resourceId <= 0 ||
            date == default ||
            date.Kind != DateTimeKind.Unspecified ||
            date.Date == DateTime.MaxValue.Date)
        {
            return BadRequest("Некорректные параметры запроса");
        }

        // Администратор может просматривать расписание скрытого ресурса.
        var lookup = await _validationService.GetResourceAsync(
            resourceId,
            includeHidden: true,
            cancellationToken: cancellationToken);

        if (lookup.Error != null)
            return StatusCode(lookup.Error.StatusCode, lookup.Error.Message);

        await _statusService.RefreshAsync(cancellationToken);

        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);

        var query = _context.Bookings
            .AsNoTracking()
            .Where(b =>
                b.ResourceId == resourceId &&
                b.StartTime < dayEnd &&
                b.EndTime > dayStart);

        if (!includeCancelled)
        {
            query = query.Where(b =>
                b.Status != BookingStatuses.Cancelled &&
                b.Status != BookingStatuses.Rejected);
        }

        var sortedQuery = query
            .OrderBy(b => b.StartTime)
            .ThenBy(b => b.Id);

        var bookings = await SelectBookingResponse(sortedQuery)
            .ToListAsync(cancellationToken);

        var usersError = await FillClientNamesAsync(bookings, cancellationToken);
        if (usersError != null)
            return StatusCode(usersError.StatusCode, usersError.Message);

        return Ok(bookings);
    }

    // GET: api/bookings/availability - доступность ресурса на интервал
    [HttpGet("availability")]
    [AllowAnonymous]
    public async Task<IActionResult> CheckAvailability(
        [FromQuery] long resourceId,
        [FromQuery] DateTime startTime,
        [FromQuery] DateTime endTime,
        CancellationToken cancellationToken)
    {
        var error = await _validationService.ValidateAsync(
            resourceId,
            startTime,
            endTime,
            cancellationToken: cancellationToken);

        if (error != null && error.StatusCode != 409)
            return StatusCode(error.StatusCode, error.Message);

        return Ok(new
        {
            resourceId,
            isAvailable = error == null,
            message = error?.Message ?? "Ресурс свободен на выбранное время"
        });
    }

    // GET: api/bookings/busy-resource-ids - занятые ресурсы для ResourcesService
    [HttpGet("busy-resource-ids")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBusyResourceIds(
        [FromQuery] DateTime startTime,
        [FromQuery] DateTime endTime,
        CancellationToken cancellationToken)
    {
        var error = _clock.ValidateInterval(startTime, endTime, requireFuture: false);

        if (error != null)
            return BadRequest(error);

        var resourceIds = await _context.Bookings
            .AsNoTracking()
            .Where(b =>
                (b.Status == BookingStatuses.Confirmed ||
                 b.Status == BookingStatuses.InUse ||
                 b.Status == BookingStatuses.Completed) &&
                b.StartTime < endTime &&
                startTime < b.EndTime)
            .Select(b => b.ResourceId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(cancellationToken);

        return Ok(new { resourceIds });
    }

    // GET: api/bookings/resource/1/has-active - есть ли действующие бронирования
    [HttpGet("resource/{resourceId:long}/has-active")]
    [AllowAnonymous]
    public async Task<IActionResult> HasActiveBookings(
        long resourceId,
        CancellationToken cancellationToken)
    {
        if (resourceId <= 0)
            return BadRequest("Некорректный ID ресурса");

        var now = _clock.Now;

        bool hasActiveBookings = await _context.Bookings
            .AsNoTracking()
            .AnyAsync(b =>
                b.ResourceId == resourceId &&
                (b.Status == BookingStatuses.Confirmed || b.Status == BookingStatuses.InUse) &&
                b.EndTime > now,
                cancellationToken);

        return Ok(new { hasActiveBookings });
    }

    // GET: api/bookings/statuses - список допустимых статусов
    [HttpGet("statuses")]
    [AllowAnonymous]
    public IActionResult GetStatuses()
    {
        return Ok(BookingStatuses.All);
    }

    // POST: api/bookings - создать бронирование
    [HttpPost]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> Create(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        // Проверяем время и существование клиента.
        if (!long.TryParse(User.FindFirst("sub")?.Value, out var clientId) || clientId <= 0)
            return Unauthorized();

        var intervalError = _clock.ValidateInterval(request.StartTime, request.EndTime);

        if (intervalError != null || request.ResourceId <= 0)
            return BadRequest(intervalError ?? "Некорректный ID клиента или ресурса");

        var clientResult = await _usersService.GetClientAsync(clientId, cancellationToken);
        if (clientResult.Error != null)
        {
            if (clientResult.Error.StatusCode == 404)
                return BadRequest("Указанный клиент не существует");

            return StatusCode(clientResult.Error.StatusCode, clientResult.Error.Message);
        }

        // Проверяем доступность ресурса, часы работы и пересечения с другими бронями.
        var error = await _validationService.ValidateAsync(
            request.ResourceId,
            request.StartTime,
            request.EndTime,
            cancellationToken: cancellationToken);

        if (error != null)
            return StatusCode(error.StatusCode, error.Message);

        if (request.StartTime <= _clock.Now)
            return Conflict("Время начала бронирования уже наступило");

        // Сохраняем подтверждённое бронирование.
        var booking = new Booking
        {
            ClientId = clientId,
            ResourceId = request.ResourceId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            CreatedAt = DateTime.UtcNow,
            Status = BookingStatuses.Confirmed
        };

        _context.Bookings.Add(booking);
        await _context.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = booking.Id },
            new { booking.Id, booking.Status });
    }

    // PUT: api/bookings/1 - изменить ресурс или время бронирования
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] UpdateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var intervalError = _clock.ValidateInterval(request.StartTime, request.EndTime);

        if (intervalError != null || request.ResourceId <= 0)
            return BadRequest(intervalError ?? "Некорректный ID ресурса");

        await _statusService.RefreshAsync(cancellationToken);

        var booking = await _context.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (booking == null)
            return NotFound("Бронирование не найдено");

        if (!CanAccessClient(booking.ClientId))
            return Forbid();

        if (booking.Status != BookingStatuses.Confirmed || booking.StartTime <= _clock.Now)
            return Conflict("Изменять можно только будущее бронирование в статусе Confirmed");

        // Исключаем текущую бронь из проверки пересечений.
        var error = await _validationService.ValidateAsync(
            request.ResourceId,
            request.StartTime,
            request.EndTime,
            id,
            cancellationToken);

        if (error != null)
            return StatusCode(error.StatusCode, error.Message);

        var now = _clock.Now;

        if (request.StartTime <= now)
            return Conflict("Время начала бронирования уже наступило");

        // Обновляем запись, только если она всё ещё допускает изменение.
        var updatedCount = await _context.Bookings
            .Where(b =>
                b.Id == id &&
                b.Status == BookingStatuses.Confirmed &&
                b.StartTime > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.ResourceId, request.ResourceId)
                .SetProperty(b => b.StartTime, request.StartTime)
                .SetProperty(b => b.EndTime, request.EndTime),
                cancellationToken);

        if (updatedCount != 1)
            return Conflict("Состояние бронирования изменилось. Обновите данные");

        return NoContent();
    }

    // DELETE: api/bookings/1 - отменить бронирование, сохранив запись в истории
    [HttpDelete("{id:long}")]
    public Task<IActionResult> Cancel(
        long id,
        CancellationToken cancellationToken)
    {
        return ChangeStatus(
            id,
            BookingStatuses.Cancelled,
            allowSameStatus: false,
            cancellationToken: cancellationToken);
    }

    // PATCH: api/bookings/1/status - изменить статус бронирования
    // InUse и Completed устанавливаются автоматически по времени
    [HttpPatch("{id:long}/status")]
    [Authorize(Roles = "Administrator")]
    public Task<IActionResult> SetStatus(
        long id,
        [FromBody] BookingStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!BookingStatuses.All.Contains(request.Status))
        {
            return Task.FromResult<IActionResult>(BadRequest("Неизвестный статус бронирования"));
        }

        return ChangeStatus(
            id,
            request.Status,
            allowSameStatus: true,
            cancellationToken: cancellationToken);
    }

    // Общая проверка и сохранение статуса для Cancel и SetStatus
    private async Task<IActionResult> ChangeStatus(
        long id,
        string targetStatus,
        bool allowSameStatus,
        CancellationToken cancellationToken)
    {
        await _statusService.RefreshAsync(cancellationToken);

        var booking = await _context.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (booking == null)
            return NotFound("Бронирование не найдено");

        if (!CanAccessClient(booking.ClientId))
            return Forbid();

        if (allowSameStatus && booking.Status == targetStatus)
            return NoContent();

        if (booking.Status != BookingStatuses.Confirmed ||
            booking.StartTime <= _clock.Now ||
            (targetStatus != BookingStatuses.Cancelled && targetStatus != BookingStatuses.Rejected))
        {
            return Conflict("Недопустимый переход статуса. Отменять и отклонять можно только будущую бронь в Confirmed");
        }

        var now = _clock.Now;

        var updatedCount = await _context.Bookings
            .Where(b =>
                b.Id == id &&
                b.Status == BookingStatuses.Confirmed &&
                b.StartTime > now)
            .ExecuteUpdateAsync(
                s => s.SetProperty(b => b.Status, targetStatus),
                cancellationToken);

        if (updatedCount != 1)
            return Conflict("Состояние бронирования изменилось. Обновите данные");

        return NoContent();
    }

    // Администратор может работать с любым клиентом, клиент — только с собой
    private bool CanAccessClient(long clientId)
    {
        if (User.IsInRole("Administrator"))
            return true;

        return long.TryParse(User.FindFirst("sub")?.Value, out var currentUserId)
            && currentUserId == clientId;
    }

    // Клиент получает имя из своей карточки, администратор — из списка клиентов
    private async Task<GatewayUsersError?> FillClientNamesAsync(
        IReadOnlyList<BookingResponse> bookings,
        CancellationToken cancellationToken)
    {
        if (bookings.Count == 0)
            return null;

        if (!User.IsInRole("Administrator"))
        {
            var clientResult = await _usersService.GetClientAsync(bookings[0].ClientId, cancellationToken);
            if (clientResult.Error != null)
                return clientResult.Error;

            foreach (var booking in bookings)
                booking.ClientName = clientResult.Client!.FullName;

            return null;
        }

        var result = await _usersService.GetClientsAsync(cancellationToken);
        if (result.Error != null)
            return result.Error;

        var clients = result.Clients!.ToDictionary(c => c.Id, c => c.FullName);
        foreach (var booking in bookings)
        {
            if (clients.TryGetValue(booking.ClientId, out var fullName))
                booking.ClientName = fullName;
        }

        return null;
    }

    // Поля бронирования из БД, имя клиента получаем из GatewayService
    private static IQueryable<BookingResponse> SelectBookingResponse(IQueryable<Booking> query)
    {
        return query.Select(b => new BookingResponse
        {
            Id = b.Id,
            ClientId = b.ClientId,
            ResourceId = b.ResourceId,
            CreatedAt = DateTime.SpecifyKind(b.CreatedAt, DateTimeKind.Utc),
            StartTime = b.StartTime,
            EndTime = b.EndTime,
            Status = b.Status
        });
    }
}

// Данные для создания бронирования
public class CreateBookingRequest
{
    public long ResourceId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
}

// Данные для изменения ресурса и времени бронирования
public class UpdateBookingRequest
{
    public long ResourceId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
}

// Новый статус бронирования
public class BookingStatusRequest
{
    public string Status { get; set; } = string.Empty;
}

// Необязательные фильтры списка бронирований
public class BookingFilterRequest
{
    public long? ClientId { get; set; }
    public long? ResourceId { get; set; }
    public string? Status { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

// Данные бронирования, возвращаемые клиенту API
public class BookingResponse
{
    public long Id { get; set; }
    public long ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public long ResourceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string Status { get; set; } = string.Empty;
}
