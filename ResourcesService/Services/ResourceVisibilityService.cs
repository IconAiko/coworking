
using System.Net.Http.Json;
using System.Text.Json;
using ResourcesService.Data;

namespace ResourcesService.Services;

public class ResourceVisibilityService
{
    private readonly ResourcesDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;

    public ResourceVisibilityService(
        ResourcesDbContext context,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
    }

    // Изменение видимости ресурса
    public async Task<ResourceVisibilityError?> SetVisibilityAsync(
        long resourceId,
        bool isAvailable,
        CancellationToken cancellationToken = default)
    {
        // Находим ресурс
        var resource = await _context.Resources.FindAsync([resourceId], cancellationToken);

        if (resource == null)
            return new(404, "Ресурс не найден");

        // Повторный запрос с тем же значением ничего не переключает.
        if (resource.IsAvailable == isAvailable)
            return null;

        // Если ресурс скрыт — делаем его доступным
        if (isAvailable)
        {
            resource.IsAvailable = true;
            await _context.SaveChangesAsync(cancellationToken);

            return null;
        }

        var error = await EnsureNoActiveBookingsAsync(resourceId, cancellationToken);
        if (error != null)
            return error;

        resource.IsAvailable = false;
        await _context.SaveChangesAsync(cancellationToken);
        return null;
    }

    // Проверяем действующие бронирования перед скрытием или изменением ресурса.
    public async Task<ResourceVisibilityError?> EnsureNoActiveBookingsAsync(
        long resourceId,
        CancellationToken cancellationToken = default)
    {
        ActiveBookingsResponse? result;

        try
        {
            var client = _httpClientFactory
                .CreateClient("BookingsService");

            using var response = await client.GetAsync(
                $"api/bookings/resource/{resourceId}/has-active", cancellationToken);

            if (!response.IsSuccessStatusCode)
                return new(503, "Ошибка сервиса бронирований");

            result = await response.Content
                .ReadFromJsonAsync<ActiveBookingsResponse>(cancellationToken);

            if (result?.HasActiveBookings == null)
                return new(503, "Получен пустой ответ сервиса");
        }
        catch (HttpRequestException)
        {
            return new(503, "Сервис бронирований недоступен");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(503, "Превышено время ожидания");
        }
        catch (JsonException)
        {
            return new(503, "Некорректный ответ сервиса");
        }

        // Если есть активные бронирования — скрытие запрещено
        if (result.HasActiveBookings.Value)
        {
            return new(409,
                "У ресурса есть действующие бронирования");
        }

        return null;
    }

}

public record ResourceVisibilityError(
    int StatusCode,
    string Message);

public record ActiveBookingsResponse(
    bool? HasActiveBookings);
