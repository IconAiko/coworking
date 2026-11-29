using BookingsService.Data;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BookingsService.Services;

public class BookingValidationService
{
    private readonly BookingsDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly BusinessClock _clock;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public BookingValidationService(
        BookingsDbContext context,
        IHttpClientFactory httpClientFactory,
        BusinessClock clock,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _clock = clock;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<BookingValidationError?> ValidateAsync(
        long resourceId,
        DateTime start,
        DateTime end,
        long? excludeBookingId = null,
        CancellationToken cancellationToken = default)
    {
        // Проверка корректности данных

        if (resourceId <= 0)
            return new(400, "Некорректный ID ресурса");

        var intervalError = _clock.ValidateInterval(start, end);
        if (intervalError != null)
            return new(400, intervalError);

        var lookup = await GetResourceAsync(resourceId, cancellationToken: cancellationToken);
        if (lookup.Error != null)
            return lookup.Error;

        var resource = lookup.Resource!;
        if (!resource.IsAvailable)
            return new(409, "Ресурс недоступен для бронирования");

        var startTime = TimeOnly.FromDateTime(start);
        var endTime = TimeOnly.FromDateTime(end);
        if (startTime < resource.OpeningTime || endTime > resource.ClosingTime)
            return new(400, "Время выходит за часы работы коворкинга");

        var bookings = _context.Bookings.AsNoTracking()
            .Where(b => b.ResourceId == resourceId
                && (b.Status == Models.BookingStatuses.Confirmed || b.Status == Models.BookingStatuses.InUse)
                && b.StartTime < end && start < b.EndTime);

        if (excludeBookingId.HasValue)
            bookings = bookings.Where(b => b.Id != excludeBookingId.Value);

        if (await bookings.AnyAsync(cancellationToken))
            return new(409, "Ресурс уже забронирован на выбранное время");

        return null;
    }

    public async Task<ResourceLookup> GetResourceAsync(
        long resourceId,
        bool includeHidden = false,
        CancellationToken cancellationToken = default)
    {
        if (resourceId <= 0)
            return new(null, new(400, "Некорректный ID ресурса"));

        // Получение информации о ресурсе

        ResourceInfo? resource;

        try
        {
            var client = _httpClientFactory
                .CreateClient("ResourcesService");

            // Для административного расписания передаём токен вошедшего администратора.
            if (includeHidden)
            {
                var authorization = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
                if (!string.IsNullOrWhiteSpace(authorization))
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
            }

            var path = includeHidden ? $"api/resources/admin/{resourceId}" : $"api/resources/{resourceId}";
            using var response = await client.GetAsync(path, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new(null, new(404, "Ресурс не найден"));

            if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                return new(null, new((int)response.StatusCode, "Нет доступа к данным ресурса"));

            if (!response.IsSuccessStatusCode)
                return new(null, new(503, "Ошибка сервиса ресурсов"));

            resource = await response.Content
                .ReadFromJsonAsync<ResourceInfo>(cancellationToken);

            if (resource == null || resource.Id != resourceId || resource.CoworkingId <= 0
                || resource.OpeningTime >= resource.ClosingTime)
                return new(null, new(503, "Некорректный ответ сервиса ресурсов"));
        }
        catch (HttpRequestException)
        {
            return new(null, new(503, "Сервис ресурсов недоступен"));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, new(503, "Превышено время ожидания сервиса ресурсов"));
        }
        catch (JsonException)
        {
            return new(null, new(503, "Некорректный ответ сервиса ресурсов"));
        }

        return new(resource, null);
    }
}

// Результат неуспешной проверки
public record BookingValidationError(
    int StatusCode,
    string Message);

public record ResourceLookup(ResourceInfo? Resource, BookingValidationError? Error);

// Данные, получаемые от ResourcesService
public class ResourceInfo
{
    public long Id { get; set; }
    public long CoworkingId { get; set; }

    public bool IsAvailable { get; set; }

    public TimeOnly OpeningTime { get; set; }

    public TimeOnly ClosingTime { get; set; }
}
