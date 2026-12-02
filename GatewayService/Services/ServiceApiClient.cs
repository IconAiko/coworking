using System.Text.Json;

namespace GatewayService.Services;

// HTTP-запросы от MVC-страниц к существующим API двух сервисов
public class ServiceApiClient(IHttpClientFactory factory, IHttpContextAccessor accessor)
{
    public async Task<T> GetAsync<T>(string service, string path, CancellationToken cancellationToken)
    {
        using var response = await SendRequestAsync(service, HttpMethod.Get, path, null, cancellationToken);
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new ApiException(503, "Сервис вернул пустой ответ");
        }
        catch (JsonException)
        {
            throw new ApiException(503, "Не удалось прочитать ответ сервиса");
        }
    }

    public async Task SendAsync(string service, HttpMethod method, string path, object? body,
        CancellationToken cancellationToken)
    {
        using var response = await SendRequestAsync(service, method, path, body, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendRequestAsync(string service, HttpMethod method,
        string path, object? body, CancellationToken cancellationToken)
    {
        using var client = factory.CreateClient(service);
        using var request = new HttpRequestMessage(method, path);
        var cookie = accessor.HttpContext?.Request.Cookies["Coworking.Auth"];
        if (!string.IsNullOrEmpty(cookie))
            request.Headers.TryAddWithoutValidation("Cookie", $"Coworking.Auth={cookie}");
        if (body != null)
            request.Content = JsonContent.Create(body);

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new ApiException(503, "Не удалось связаться с сервисом. Проверьте, что все три сервиса запущены");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(503, "Сервис не ответил вовремя. Попробуйте ещё раз");
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            var message = await response.Content.ReadAsStringAsync(cancellationToken);
            if ((int)response.StatusCode >= 500)
                message = "Сервис временно недоступен. Попробуйте ещё раз";
            else
            {
                try
                {
                    using var json = JsonDocument.Parse(message);
                    var root = json.RootElement;
                    if (root.ValueKind == JsonValueKind.String)
                        message = root.GetString() ?? "Ошибка запроса";
                    else if (root.TryGetProperty("errors", out var errors))
                        message = string.Join(" ", errors.EnumerateObject()
                            .SelectMany(p => p.Value.EnumerateArray()).Select(v => v.GetString()));
                    else if (root.TryGetProperty("title", out var title))
                        message = title.GetString() ?? "Ошибка запроса";
                }
                catch (JsonException) { }
            }
            if (string.IsNullOrWhiteSpace(message))
                message = response.StatusCode == System.Net.HttpStatusCode.Forbidden
                    ? "У вас нет доступа к этому действию" : "Не удалось выполнить запрос";
            throw new ApiException((int)response.StatusCode, message);
        }
    }
}

public class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
