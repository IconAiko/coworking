using GatewayService.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace GatewayService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Client,Administrator")]
public class UsersController(UsersService users) : ControllerBase
{
    // Просмотр пользователей для  администрации
    [HttpGet]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? role,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (role != null && role != "Client" && role != "Administrator")
            return BadRequest("Роль должна быть Client или Administrator");

        return Ok(await users.GetAllAsync(search, role, cancellationToken));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken)
    {
        // Клиент видит только собственную карточку, администратор — любую
        if (!User.IsInRole("Administrator"))
        {
            if (!long.TryParse(User.FindFirst("sub")?.Value, out var currentUserId) || currentUserId != id)
                return Forbid();
        }

        var user = await users.GetByIdAsync(id, cancellationToken);

        return user == null ? NotFound("Пользователь не найден") : Ok(user);
    }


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
