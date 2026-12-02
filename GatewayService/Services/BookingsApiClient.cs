using System.Globalization;
using GatewayService.ViewModels;
using Microsoft.AspNetCore.WebUtilities;

namespace GatewayService.Services;

public class BookingsApiClient(ServiceApiClient api)
{
    public Task<List<BookingInfo>> ForClientAsync(long id, CancellationToken ct) =>
        api.GetAsync<List<BookingInfo>>("BookingsService", $"api/bookings/client/{id}", ct);
    public Task<BookingInfo> BookingAsync(long id, CancellationToken ct) =>
        api.GetAsync<BookingInfo>("BookingsService", $"api/bookings/{id}", ct);

    public Task<List<BookingInfo>> AllAsync(BookingsListViewModel filter, CancellationToken ct)
    {
        var query = new Dictionary<string, string?>
        {
            ["status"] = filter.Status,
            ["clientId"] = filter.ClientId?.ToString(CultureInfo.InvariantCulture),
            ["from"] = filter.From?.ToDateTime(TimeOnly.MinValue).ToString("s"),
            ["to"] = filter.To?.AddDays(1).ToDateTime(TimeOnly.MinValue).ToString("s")
        };
        return api.GetAsync<List<BookingInfo>>("BookingsService", QueryHelpers.AddQueryString("api/bookings", query), ct);
    }

    public Task<BusyResourcesInfo> BusyAsync(DateTime start, DateTime end, CancellationToken ct) =>
        api.GetAsync<BusyResourcesInfo>("BookingsService", QueryHelpers.AddQueryString("api/bookings/busy-resource-ids",
            new Dictionary<string, string?> { ["startTime"] = start.ToString("s"), ["endTime"] = end.ToString("s") }), ct);

    public Task<List<BookingInfo>> ScheduleAsync(long resourceId, DateOnly date, bool cancelled, CancellationToken ct) =>
        api.GetAsync<List<BookingInfo>>("BookingsService",
            $"api/bookings/resource/{resourceId}/schedule?date={date:yyyy-MM-dd}&includeCancelled={cancelled.ToString().ToLowerInvariant()}", ct);

    public Task SaveAsync(BookingForm form, CancellationToken ct) =>
        api.SendAsync("BookingsService", form.Id == 0 ? HttpMethod.Post : HttpMethod.Put,
            form.Id == 0 ? "api/bookings" : $"api/bookings/{form.Id}", new
            {
                form.ResourceId, StartTime = form.Date.ToDateTime(form.Start), EndTime = form.Date.ToDateTime(form.End)
            }, ct);
    public Task CancelAsync(long id, CancellationToken ct) =>
        api.SendAsync("BookingsService", HttpMethod.Delete, $"api/bookings/{id}", null, ct);
    public Task StatusAsync(long id, string status, CancellationToken ct) =>
        api.SendAsync("BookingsService", HttpMethod.Patch, $"api/bookings/{id}/status", new { status }, ct);
}
