using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using ResourcesService.Data;
using ResourcesService.Models;
using ResourcesService.Services;

namespace ResourcesService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CoworkingsController : ControllerBase
{
    private readonly ResourcesDbContext _context;
    private readonly ResourceVisibilityService _visibilityService;

    public CoworkingsController(
        ResourcesDbContext context,
        ResourceVisibilityService visibilityService)
    {
        _context = context;
        _visibilityService = visibilityService;
    }

    // GET: api/coworkings - все коворкинги
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var coworkings = await _context.Coworkings
            .AsNoTracking()
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Address,
                c.ContactPhone,
                c.Description,
                c.OpeningTime,
                c.ClosingTime
            })
            .ToListAsync();

        return Ok(coworkings);
    }

    // GET: api/coworkings/1 - конкретный коворкинг
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        var coworking = await _context.Coworkings
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Address,
                c.ContactPhone,
                c.Description,
                c.OpeningTime,
                c.ClosingTime
            })
            .FirstOrDefaultAsync();

        if (coworking == null)
            return NotFound("Коворкинг не найден");

        return Ok(coworking);
    }

    // POST: api/coworkings - создать коворкинг
    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Create(
        [FromBody] CreateCoworkingRequest request)
    {
        var validationError = Validate(request);
        if (validationError != null)
            return BadRequest(validationError);

        var coworking = new Coworking
        {
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            ContactPhone = request.ContactPhone,
            Description = request.Description,
            OpeningTime = request.OpeningTime,
            ClosingTime = request.ClosingTime
        };

        _context.Coworkings.Add(coworking);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = coworking.Id },
            new { coworking.Id });
    }

    // PUT: api/coworkings/1 - изменить сведения о коворкинге
    [HttpPut("{id:long}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] CreateCoworkingRequest request)
    {
        var validationError = Validate(request);
        if (validationError != null)
            return BadRequest(validationError);

        var coworking = await _context.Coworkings.FindAsync(id);
        if (coworking == null)
            return NotFound("Коворкинг не найден");

        if (coworking.OpeningTime != request.OpeningTime || coworking.ClosingTime != request.ClosingTime)
        {
            var resourceIds = await _context.Resources.Where(r => r.CoworkingId == id)
                .Select(r => r.Id).ToListAsync(HttpContext.RequestAborted);
            foreach (var resourceId in resourceIds)
            {
                var error = await _visibilityService.EnsureNoActiveBookingsAsync(resourceId, HttpContext.RequestAborted);
                if (error != null)
                    return StatusCode(error.StatusCode, error.StatusCode == 409
                        ? "Нельзя менять часы работы коворкинга с действующими бронированиями"
                        : error.Message);
            }
        }

        coworking.Name = request.Name.Trim();
        coworking.Address = request.Address.Trim();
        coworking.ContactPhone = request.ContactPhone;
        coworking.Description = request.Description;
        coworking.OpeningTime = request.OpeningTime;
        coworking.ClosingTime = request.ClosingTime;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    private static string? Validate(CreateCoworkingRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Address))
            return "Название и адрес обязательны";

        if (request.OpeningTime >= request.ClosingTime)
            return "Некорректное время работы";

        return null;
    }
}

// DTO
public class CreateCoworkingRequest
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TimeOnly OpeningTime { get; set; }
    public TimeOnly ClosingTime { get; set; }
}
