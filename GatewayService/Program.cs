using GatewayService.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("MySQL connection string not configured.");

builder.Services.AddDbContext<GatewayDbContext>(options =>
    options.UseMySQL(connectionString, mysql =>
        mysql.MigrationsHistoryTable("__GatewayMigrationsHistory")));

var app = builder.Build();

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

// В этом макете Gateway обслуживает пользователей.
// Регистрацию, вход и перенаправление запросов добавим отдельно.
app.Run();
