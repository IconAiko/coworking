using System.Net;
using System.Text.Json;

namespace BookingsService.Services;

// Получаем сведения о клиентах через HTTP, без ссылки на модели GatewayService.
public class GatewayUsersService
{
    private readonly IHttpClientFactory _httpClientFactory;

    public GatewayUsersService(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<(GatewayClientInfo? Client, GatewayUsersError? Error)> GetClientAsync(
        long clientId,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("GatewayService");
            using var response = await client.GetAsync($"api/users/{clientId}", cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, new(404, "Клиент не найден"));

            if (!response.IsSuccessStatusCode)
                return (null, new(503, "Ошибка сервиса пользователей"));

            var user = await response.Content.ReadFromJsonAsync<GatewayClientInfo>(cancellationToken);
            if (user == null || user.Id != clientId)
                return (null, new(503, "Некорректный ответ сервиса пользователей"));

            if (user.Role != "Client")
                return (null, new(404, "Клиент не найден"));

            return (user, null);
        }
        catch (HttpRequestException)
        {
            return (null, new(503, "Сервис пользователей недоступен"));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, new(503, "Превышено время ожидания сервиса пользователей"));
        }
        catch (JsonException)
        {
            return (null, new(503, "Некорректный ответ сервиса пользователей"));
        }
    }

    public async Task<(List<GatewayClientInfo>? Clients, GatewayUsersError? Error)> GetClientsAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("GatewayService");
            using var response = await client.GetAsync("api/users?role=Client", cancellationToken);

            if (!response.IsSuccessStatusCode)
                return (null, new(503, "Ошибка сервиса пользователей"));

            var clients = await response.Content.ReadFromJsonAsync<List<GatewayClientInfo>>(cancellationToken);
            if (clients == null)
                return (null, new(503, "Некорректный ответ сервиса пользователей"));

            return (clients, null);
        }
        catch (HttpRequestException)
        {
            return (null, new(503, "Сервис пользователей недоступен"));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, new(503, "Превышено время ожидания сервиса пользователей"));
        }
        catch (JsonException)
        {
            return (null, new(503, "Некорректный ответ сервиса пользователей"));
        }
    }
}

// Только поля ответа, необходимые BookingsService. Это не модель таблицы Users.
public class GatewayClientInfo
{
    public long Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}

public record GatewayUsersError(int StatusCode, string Message);
