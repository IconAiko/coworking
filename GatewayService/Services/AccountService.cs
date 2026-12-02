using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using GatewayService.Controllers;
using GatewayService.Data;
using GatewayService.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace GatewayService.Services;

// Общая регистрация и проверка пароля для API и обычных страниц
public class AccountService(GatewayDbContext context, IPasswordHasher<User> passwordHasher)
{
    public async Task<AccountResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var validationError = ValidateRegistration(request);
        if (validationError != null)
            return new(null, 400, validationError);

        var email = request.Email.Trim().ToLowerInvariant();

        bool emailExists = await context.Users
            .AnyAsync(u => u.Email.ToLower() == email, cancellationToken);

        if (emailExists)
            return new(null, 409, "Пользователь с таким email уже зарегистрирован");

        // Роль всегда Client. Пароль сохраняется только в виде хеша
        var client = new Client
        {
            FullName = request.FullName.Trim(),
            Email = email,
            ContactPhone = request.ContactPhone.Trim(),
            RegisteredAt = DateTime.UtcNow
        };

        client.PasswordHash = passwordHasher.HashPassword(client, request.Password);

        context.Clients.Add(client);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is MySqlException { Number: 1062 })
        {
            return new(null, 409, "Пользователь с таким email уже зарегистрирован");
        }

        return new(client, 201);
    }

    public async Task<AccountResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return new(null, 400, "Укажите email и пароль");

        if (request.Email.Trim().Length > 255 || request.Password.Length > 128)
            return new(null, 400, "Email или пароль слишком длинный");

        var email = request.Email.Trim().ToLowerInvariant();

        var user = await context.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email, cancellationToken);

        if (user == null)
            return new(null, 401, "Неверный email или пароль");

        PasswordVerificationResult passwordResult;

        try
        {
            passwordResult = passwordHasher.VerifyHashedPassword(
                user, user.PasswordHash, request.Password);
        }
        catch (FormatException)
        {
            return new(null, 401, "Неверный email или пароль");
        }

        if (passwordResult == PasswordVerificationResult.Failed)
            return new(null, 401, "Неверный email или пароль");

        if (passwordResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await context.SaveChangesAsync(cancellationToken);
        }

        return new(user, 200);
    }

    public static async Task SignInAsync(HttpContext httpContext, User user)
    {
        var claims = new List<Claim>
        {
            new Claim("sub", user.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim("role", user.Role),
            new Claim(ClaimTypes.Name, user.FullName)
        };
        var identity = new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme,
            ClaimTypes.Name, "role");

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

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

public record AccountResult(User? User, int StatusCode, string? Error = null);
