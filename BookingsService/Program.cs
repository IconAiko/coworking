using Microsoft.EntityFrameworkCore;
using BookingsService.Data;
using BookingsService.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSingleton(new BusinessClock(
    builder.Configuration["BusinessTimeZone"] ?? "Europe/Moscow"));
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "MySQL connection string not configured.");

builder.Services.AddDbContext<BookingsDbContext>(options =>
    options.UseMySQL(connectionString, mysql =>
        mysql.MigrationsHistoryTable("__BookingsMigrationsHistory")));

builder.Services.AddHttpClient("ResourcesService", client =>
{
    var serviceUrl = builder.Configuration[
        "Services:ResourcesServiceUrl"]
        ?? throw new InvalidOperationException(
            "Не указан адрес ResourcesService");

    client.BaseAddress = new Uri(serviceUrl);

    client.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddScoped<BookingValidationService>();
builder.Services.AddHttpClient("GatewayService", client =>
{
    var serviceUrl = builder.Configuration["Services:GatewayServiceUrl"]
        ?? throw new InvalidOperationException("Не указан адрес GatewayService");

    client.BaseAddress = new Uri(serviceUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddScoped<GatewayUsersService>();
builder.Services.AddScoped<BookingStatusService>();
builder.Services.AddHostedService<BookingStatusWorker>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUi(options =>
    {
        options.DocumentPath = "/openapi/v1.json";
    });
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
