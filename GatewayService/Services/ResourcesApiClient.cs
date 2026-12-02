using GatewayService.ViewModels;

namespace GatewayService.Services;

public class ResourcesApiClient(ServiceApiClient api)
{
    public Task<List<CoworkingInfo>> CoworkingsAsync(CancellationToken ct) =>
        api.GetAsync<List<CoworkingInfo>>("ResourcesService", "api/coworkings", ct);
    public Task<CoworkingInfo> CoworkingAsync(long id, CancellationToken ct) =>
        api.GetAsync<CoworkingInfo>("ResourcesService", $"api/coworkings/{id}", ct);
    public Task<List<ResourceInfo>> ResourcesAsync(bool admin, CancellationToken ct) =>
        api.GetAsync<List<ResourceInfo>>("ResourcesService", admin ? "api/resources/admin" : "api/resources", ct);
    public Task<ResourceInfo> ResourceAsync(long id, bool admin, CancellationToken ct) =>
        api.GetAsync<ResourceInfo>("ResourcesService", admin ? $"api/resources/admin/{id}" : $"api/resources/{id}", ct);

    public Task SaveCoworkingAsync(CoworkingForm form, CancellationToken ct) =>
        api.SendAsync("ResourcesService", form.Id.HasValue ? HttpMethod.Put : HttpMethod.Post,
            form.Id.HasValue ? $"api/coworkings/{form.Id}" : "api/coworkings", new
            {
                form.Name, form.Address, ContactPhone = form.ContactPhone ?? "",
                Description = form.Description ?? "", form.OpeningTime, form.ClosingTime
            }, ct);

    public Task SaveResourceAsync(ResourceForm form, CancellationToken ct) =>
        api.SendAsync("ResourcesService", form.Id.HasValue ? HttpMethod.Put : HttpMethod.Post,
            form.Id.HasValue ? $"api/resources/{form.Id}" : "api/resources", new
            {
                form.Name, form.Type, Description = form.Description ?? "", form.Capacity,
                form.PricePerHour, form.CoworkingId
            }, ct);

    public Task VisibilityAsync(long id, bool isAvailable, CancellationToken ct) =>
        api.SendAsync("ResourcesService", HttpMethod.Patch, $"api/resources/{id}/visibility", new { isAvailable }, ct);
}
