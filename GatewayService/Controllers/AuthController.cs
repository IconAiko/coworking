using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using GatewayService.Models;
using GatewayService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(AccountService accounts) : ControllerBase
{
    // POST: api/auth/register - зарегистрировать клиента
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accounts.RegisterAsync(request, cancellationToken);
        if (result.Error != null)
            return StatusCode(result.StatusCode, result.Error);
        var client = (Client)result.User!;

        return CreatedAtAction(
            nameof(UsersController.GetById),
            "Users",
            new { id = client.Id },
            new
            {
                client.Id,
                client.FullName,
                client.Email,
                client.Role,
                client.ContactPhone,
                client.RegisteredAt
            });
    }

    // POST: api/auth/login - проверить пароль и запомнить вход в cookie
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accounts.LoginAsync(request, cancellationToken);
        if (result.Error != null)
            return StatusCode(result.StatusCode, result.Error);
        var user = result.User!;
        await AccountService.SignInAsync(HttpContext, user);

        return Ok(new { userId = user.Id, user.FullName, user.Email, user.Role });
    }

    // POST: api/auth/logout - удалить cookie входа из браузера
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    // GET: api/auth/me - проверить, под кем сейчас выполнен вход
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        return Ok(new
        {
            userId = long.Parse(User.FindFirst("sub")!.Value, CultureInfo.InvariantCulture),
            fullName = User.Identity!.Name,
            role = User.FindFirst("role")!.Value
        });
    }


}

// Данные для регистрации
public class RegisterRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
