using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GatewayService.Data;
using GatewayService.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MySql.Data.MySqlClient;

namespace GatewayService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly GatewayDbContext _context;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IConfiguration _configuration;

    public AuthController(
        GatewayDbContext context,
        IPasswordHasher<User> passwordHasher,
        IConfiguration configuration)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
    }

    // POST: api/auth/register - зарегистрировать клиента
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateRegistration(request);
        if (validationError != null)
            return BadRequest(validationError);

        var email = request.Email.Trim().ToLowerInvariant();

        bool emailExists = await _context.Users
            .AnyAsync(u => u.Email.ToLower() == email, cancellationToken);

        if (emailExists)
            return Conflict("Пользователь с таким email уже зарегистрирован");

        // Роль всегда Client. Пароль сохраняется только в виде хеша
        var client = new Client
        {
            FullName = request.FullName.Trim(),
            Email = email,
            ContactPhone = request.ContactPhone.Trim(),
            RegisteredAt = DateTime.UtcNow
        };

        client.PasswordHash = _passwordHasher.HashPassword(client, request.Password);

        _context.Clients.Add(client);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is MySqlException { Number: 1062 })
        {
            return Conflict("Пользователь с таким email уже зарегистрирован");
        }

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

    // POST: api/auth/login - войти и получить токен
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return BadRequest("Укажите email и пароль");

        if (request.Email.Trim().Length > 255 || request.Password.Length > 128)
            return BadRequest("Email или пароль слишком длинный");

        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email, cancellationToken);

        if (user == null)
            return Unauthorized("Неверный email или пароль");

        PasswordVerificationResult passwordResult;

        try
        {
            passwordResult = _passwordHasher.VerifyHashedPassword(
                user, user.PasswordHash, request.Password);
        }
        catch (FormatException)
        {
            return Unauthorized("Неверный email или пароль");
        }

        if (passwordResult == PasswordVerificationResult.Failed)
            return Unauthorized("Неверный email или пароль");

        var key = _configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
            return StatusCode(503, "Вход временно недоступен");

        if (passwordResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
            await _context.SaveChangesAsync(cancellationToken);
        }

        var response = CreateToken(user, key);

        return Ok(response);
    }

    private LoginResponse CreateToken(User user, string key)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(_configuration.GetValue<int>("Jwt:ExpirationMinutes", 60));

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim("role", user.Role),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        return new LoginResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresAt = expiresAt,
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role
        };
    }

    private static string? ValidateRegistration(RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            return "Укажите ФИО";

        if (string.IsNullOrWhiteSpace(request.Email) ||
            request.Email.Trim().Length > 255 ||
            !new EmailAddressAttribute().IsValid(request.Email.Trim()))
            return "Укажите корректный email не длиннее 255 символов";

        if (string.IsNullOrWhiteSpace(request.ContactPhone))
            return "Укажите контактный телефон";

        if (string.IsNullOrWhiteSpace(request.Password) ||
            request.Password.Length < 8 || request.Password.Length > 128)
            return "Пароль должен содержать от 8 до 128 символов";

        return null;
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

public class LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }
    public long UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}
