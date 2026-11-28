using BookingsService.Data;
using BookingsService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookingsService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController(BookingsDbContext context) : ControllerBase
{
    // Просмотр пользователей для будущей административной части. Пароли не выдаются.
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? role,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (role != null && role != "Client" && role != "Administrator")
            return BadRequest("Роль должна быть Client или Administrator");

        var query = context.Users.AsNoTracking();
        if (role != null)
            query = query.Where(u => u.Role == role);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }

        return Ok(await Project(query.OrderBy(u => u.Id))
            .ToListAsync(cancellationToken));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        var user = await Project(context.Users.AsNoTracking().Where(u => u.Id == id))
            .FirstOrDefaultAsync(cancellationToken);

        return user == null ? NotFound("Пользователь не найден") : Ok(user);
    }

    private static IQueryable<UserResponse> Project(IQueryable<User> query) => query.Select(u => new UserResponse
    {
        Id = u.Id,
        FullName = u.FullName,
        Email = u.Email,
        Role = u.Role,
        RegisteredAt = DateTime.SpecifyKind(u.RegisteredAt, DateTimeKind.Utc),
        ContactPhone = u is Client ? ((Client)u).ContactPhone : null,
        Position = u is Administrator ? ((Administrator)u).Position : null
    });
}

public class UserResponse
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; }
    public string? ContactPhone { get; set; }
    public string? Position { get; set; }
}
