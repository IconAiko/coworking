using GatewayService.Controllers;
using GatewayService.Models;
using GatewayService.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Tests;

public class AccountTests
{
    [Fact]
    public async Task Register_CreatesClientAndHashesPassword()
    {
        using var database = new TestDatabase();
        using var context = database.CreateGatewayContext();
        var hasher = new PasswordHasher<User>();
        var service = new AccountService(context, hasher);
        var request = Registration();

        var result = await service.RegisterAsync(request, CancellationToken.None);

        Assert.Equal(201, result.StatusCode);
        Assert.Null(result.Error);
        var saved = Assert.IsType<Client>(await context.Users.AsNoTracking().SingleAsync());
        Assert.Equal("Client", saved.Role);
        Assert.Equal("client@example.test", saved.Email);
        Assert.NotEqual(request.Password, saved.PasswordHash);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(saved, saved.PasswordHash, request.Password));
    }

    [Fact]
    public async Task Register_DuplicateEmailIsRejectedRegardlessOfCase()
    {
        using var database = new TestDatabase();
        using var context = database.CreateGatewayContext();
        var service = new AccountService(context, new PasswordHasher<User>());
        await service.RegisterAsync(Registration(), CancellationToken.None);
        var duplicate = Registration();
        duplicate.Email = " CLIENT@EXAMPLE.TEST ";

        var result = await service.RegisterAsync(duplicate, CancellationToken.None);

        Assert.Equal(409, result.StatusCode);
        Assert.NotNull(result.Error);
        Assert.Null(result.User);
        Assert.Equal(1, await context.Users.CountAsync());
    }

    [Fact]
    public async Task Login_CorrectCredentialsReturnRegisteredUser()
    {
        using var database = new TestDatabase();
        using var context = database.CreateGatewayContext();
        var service = new AccountService(context, new PasswordHasher<User>());
        var registration = await service.RegisterAsync(Registration(), CancellationToken.None);

        var result = await service.LoginAsync(new LoginRequest
        {
            Email = " CLIENT@EXAMPLE.TEST ",
            Password = "Password123!"
        }, CancellationToken.None);

        Assert.Equal(200, result.StatusCode);
        Assert.Null(result.Error);
        Assert.NotNull(result.User);
        Assert.Equal(registration.User!.Id, result.User.Id);
        Assert.Equal("Client", result.User.Role);
    }

    [Theory]
    [InlineData("client@example.test", "WrongPassword123!")]
    [InlineData("missing@example.test", "Password123!")]
    public async Task Login_InvalidCredentialsAreRejected(string email, string password)
    {
        using var database = new TestDatabase();
        using var context = database.CreateGatewayContext();
        var service = new AccountService(context, new PasswordHasher<User>());
        await service.RegisterAsync(Registration(), CancellationToken.None);

        var result = await service.LoginAsync(new LoginRequest
        {
            Email = email,
            Password = password
        }, CancellationToken.None);

        Assert.Equal(401, result.StatusCode);
        Assert.NotNull(result.Error);
        Assert.Null(result.User);
    }

    private static RegisterRequest Registration() => new()
    {
        FullName = "Тестовый клиент",
        Email = "client@example.test",
        ContactPhone = "+79990000000",
        Password = "Password123!"
    };
}
