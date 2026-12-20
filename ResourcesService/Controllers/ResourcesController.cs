using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using ResourcesService.Data;
using ResourcesService.Models;
using ResourcesService.Services;
using System.Net.Http.Json;
using System.Text.Json;

namespace ResourcesService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ResourcesController : ControllerBase
{
    private readonly ResourcesDbContext _context;
    private readonly ResourceVisibilityService _visibilityService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly BusinessClock _clock;

    public ResourcesController(
        ResourcesDbContext context,
        ResourceVisibilityService visibilityService,
        IHttpClientFactory httpClientFactory,
        BusinessClock clock)
    {
        _context = context;
        _visibilityService = visibilityService;
        _httpClientFactory = httpClientFactory;
        _clock = clock;
    }

    // GET: api/resources - каталог видимых ресурсов с поиском и фильтрами
    [HttpGet]
    public Task<IActionResult> GetAll(
        [FromQuery] ResourceFilterRequest filter)
    {
        return GetCatalog(filter, includeHidden: false);
    }

    // GET: api/resources/admin - все ресурсы, включая скрытые
    [HttpGet("admin")]
    [Authorize(Roles = "Administrator")]
    public Task<IActionResult> GetForAdministration(
        [FromQuery] ResourceFilterRequest filter)
    {
        return GetCatalog(filter, includeHidden: true);
    }

    private async Task<IActionResult> GetCatalog(
        ResourceFilterRequest filter,
        bool includeHidden)
    {
        var validationError = ResourceSearch.ValidateFilter(filter);
        if (validationError != null)
            return BadRequest(validationError);

        var query = _context.Resources.AsNoTracking();
        if (!includeHidden)
            query = query.Where(r => r.IsAvailable);

        var resources = await ResourceSearch.ApplyFilters(query, filter)
            .OrderBy(r => r.Name).ThenBy(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.ResourceTypeId,
                Type = r.ResourceType.Name,
                r.Description,
                r.Capacity,
                r.PricePerHour,
                r.IsAvailable,
                r.CoworkingId,
                CoworkingName = r.Coworking.Name
            })
            .ToListAsync();

        return Ok(resources);
    }

    // GET: api/resources/1 - видимый ресурс; скрытый возвращает 404
    [HttpGet("{id:long}")]
    public Task<IActionResult> GetById(long id)
    {
        return GetResource(id, includeHidden: false);
    }

    // GET: api/resources/admin/1 - ресурс независимо от его видимости
    [HttpGet("admin/{id:long}")]
    [Authorize(Roles = "Administrator")]
    public Task<IActionResult> GetForAdministrationById(long id)
    {
        return GetResource(id, includeHidden: true);
    }

    private async Task<IActionResult> GetResource(long id, bool includeHidden)
    {
        var resource = await _context.Resources
            .AsNoTracking()
            .Where(r => r.Id == id && (includeHidden || r.IsAvailable))
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.ResourceTypeId,
                Type = r.ResourceType.Name,
                r.Description,
                r.Capacity,
                r.PricePerHour,
                r.IsAvailable,
                r.CoworkingId,
                CoworkingName = r.Coworking.Name,
                OpeningTime = r.Coworking.OpeningTime,
                ClosingTime = r.Coworking.ClosingTime
            })
            .FirstOrDefaultAsync();

        if (resource == null)
            return NotFound("Ресурс не найден");

        return Ok(resource);
    }


    // GET: api/resources/available - свободные ресурсы на интервал
    [HttpGet("available")]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] DateTime startTime,
        [FromQuery] DateTime endTime,
        [FromQuery] ResourceFilterRequest filter)
    {
        var intervalError = _clock.ValidateInterval(startTime, endTime);
        if (intervalError != null)
            return BadRequest(intervalError);

        var validationError = ResourceSearch.ValidateFilter(filter);
        if (validationError != null)
            return BadRequest(validationError);

        // Получаем занятые ресурсы от BookingsService
        BusyResourcesResponse? busy;

        try
        {
            var client = _httpClientFactory
                .CreateClient("BookingsService");

            var start = Uri.EscapeDataString(
                startTime.ToString("O"));

            var end = Uri.EscapeDataString(
                endTime.ToString("O"));

            using var response = await client.GetAsync(
                $"api/bookings/busy-resource-ids" +
                $"?startTime={start}&endTime={end}");

            if (!response.IsSuccessStatusCode)
                return StatusCode(503,
                    "Ошибка сервиса бронирований");

            busy = await response.Content
                .ReadFromJsonAsync<BusyResourcesResponse>();

            if (busy?.ResourceIds == null)
                return StatusCode(503,
                    "Некорректный ответ сервиса бронирований");
        }
        catch (HttpRequestException)
        {
            return StatusCode(503,
                "Сервис бронирований недоступен");
        }
        catch (TaskCanceledException)
        {
            return StatusCode(503,
                "Превышено время ожидания сервиса бронирований");
        }
        catch (JsonException)
        {
            return StatusCode(503,
                "Некорректный JSON от сервиса бронирований");
        }

        // Только отображаемые ресурсы
        var query = _context.Resources
            .AsNoTracking()
            .Include(r => r.Coworking)
            .Include(r => r.ResourceType)
            .Where(r => r.IsAvailable);

        var resources = await ResourceSearch.ApplyFilters(query, filter)
            .OrderBy(r => r.Name).ThenBy(r => r.Id)
            .ToListAsync();

        var busyIds = busy.ResourceIds.ToHashSet();

        var startClock = TimeOnly.FromDateTime(startTime);
        var endClock = TimeOnly.FromDateTime(endTime);

        var available = resources
            .Where(r =>
                !busyIds.Contains(r.Id) &&
                r.Coworking != null &&
                r.Coworking.OpeningTime <= startClock &&
                r.Coworking.ClosingTime >= endClock)
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.ResourceTypeId,
                Type = r.ResourceType.Name,
                r.Capacity,
                r.PricePerHour,
                r.CoworkingId,
                CoworkingName = r.Coworking.Name
            })
            .ToList();

        return Ok(available);
    }


    // POST: api/resources - создать ресурс
    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Create(
        [FromBody] ResourceRequest request)
    {
        var validationError = Validate(request);
        if (validationError != null)
            return BadRequest(validationError);

        bool coworkingExists = await _context.Coworkings
            .AnyAsync(c => c.Id == request.CoworkingId);

        if (!coworkingExists)
            return BadRequest("Указанный коворкинг не существует");

        if (!await _context.ResourceTypes.AnyAsync(t => t.Id == request.ResourceTypeId))
            return BadRequest("Указанный тип ресурса не существует");

        var resource = new Resource
        {
            Name = request.Name.Trim(),
            ResourceTypeId = request.ResourceTypeId,
            Description = request.Description,
            Capacity = request.Capacity,
            PricePerHour = request.PricePerHour,
            CoworkingId = request.CoworkingId
        };

        _context.Resources.Add(resource);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = resource.Id },
            new { resource.Id });
    }

    // PUT: api/resources/1 - изменить ресурс
    [HttpPut("{id:long}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] ResourceRequest request)
    {
        var validationError = Validate(request);
        if (validationError != null)
            return BadRequest(validationError);

        var resource = await _context.Resources.FindAsync(id);

        if (resource == null)
            return NotFound("Ресурс не найден");

        bool coworkingExists = await _context.Coworkings
            .AnyAsync(c => c.Id == request.CoworkingId);

        if (!coworkingExists)
            return BadRequest("Указанный коворкинг не существует");

        if (!await _context.ResourceTypes.AnyAsync(t => t.Id == request.ResourceTypeId))
            return BadRequest("Указанный тип ресурса не существует");

        if (resource.CoworkingId != request.CoworkingId)
        {
            var error = await _visibilityService.EnsureNoActiveBookingsAsync(id, HttpContext.RequestAborted);
            if (error != null)
                return StatusCode(error.StatusCode, error.Message);
        }

        resource.Name = request.Name.Trim();
        resource.ResourceTypeId = request.ResourceTypeId;
        resource.Description = request.Description;
        resource.Capacity = request.Capacity;
        resource.PricePerHour = request.PricePerHour;
        resource.CoworkingId = request.CoworkingId;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    // PATCH: api/resources/1/visibility - явно задать видимость ресурса
    [HttpPatch("{id:long}/visibility")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> SetVisibility(
        long id,
        [FromBody] ResourceVisibilityRequest request)
    {
        if (!request.IsAvailable.HasValue)
            return BadRequest("Укажите isAvailable: true или false");

        var error = await _visibilityService.SetVisibilityAsync(
            id, request.IsAvailable.Value, HttpContext.RequestAborted);

        if (error != null)
            return StatusCode(error.StatusCode, error.Message);

        return NoContent();
    }

    //Проверка валидности ресурса
    private static string? Validate(ResourceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return "Название ресурса обязательно";

        if (request.ResourceTypeId <= 0)
            return "Тип ресурса обязателен";

        if (request.Capacity <= 0)
            return "Вместимость должна быть больше нуля";

        if (request.PricePerHour < 0)
            return "Стоимость не может быть отрицательной";

        if (request.PricePerHour > 99999999.99m || decimal.Round(request.PricePerHour, 2) != request.PricePerHour)
            return "Стоимость должна быть не больше 99999999.99 и содержать не более двух знаков после точки";

        if (request.CoworkingId <= 0)
            return "Некорректный ID коворкинга";

        return null;
    }
}

// Параметры ресурса
public class ResourceRequest
{
    public string Name { get; set; } = string.Empty;
    public long ResourceTypeId { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public decimal PricePerHour { get; set; }
    public long CoworkingId { get; set; }
}

//Занятые ресурсы
public class BusyResourcesResponse
{
    public List<long>? ResourceIds { get; set; }
}

// Параметры фильтров
public class ResourceFilterRequest
{
    public string? Name { get; set; }
    public long? ResourceTypeId { get; set; }
    public int? MinCapacity { get; set; }
    public decimal? MaxPrice { get; set; }
    public long? CoworkingId { get; set; }
}

public class ResourceVisibilityRequest
{
    // false — ресурс скрыт из клиентского каталога
    public bool? IsAvailable { get; set; }
}
