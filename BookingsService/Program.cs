using Microsoft.EntityFrameworkCore;
using BookingsService.Data;
using BookingsService.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Проверяем подпись, срок действия и назначение токена во всех сервисах
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Не настроен Jwt:Key в User Secrets");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var id = context.Principal?.FindFirst("sub")?.Value;
                var role = context.Principal?.FindFirst("role")?.Value;
                if (!long.TryParse(id, out var userId) || userId <= 0 ||
                    (role != "Client" && role != "Administrator"))
                {
                    context.Fail("Некорректные данные пользователя в токене");
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(new BusinessClock(
    builder.Configuration["BusinessTimeZone"] ?? "Europe/Moscow"));
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    // Кнопка Authorize в Swagger принимает accessToken без слова Bearer.
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Вставьте accessToken"
            }
        };
        return Task.CompletedTask;
    });

    options.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
            });
        }
        return Task.CompletedTask;
    });
});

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
app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
