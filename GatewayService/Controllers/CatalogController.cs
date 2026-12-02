using GatewayService.Services;
using GatewayService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

[AllowAnonymous]
public class CatalogController(ResourcesApiClient resources, BookingsApiClient bookings) : WebController
{
    [HttpGet]
    public async Task<IActionResult> Index(CatalogViewModel model, CancellationToken ct)
    {
        var coworkings = await resources.CoworkingsAsync(ct);
        var items = await resources.ResourcesAsync(false, ct);
        if (model.MinCapacity < 1 || model.MaxPrice < 0)
            ModelState.AddModelError("", "Укажите положительную вместимость и неотрицательную стоимость");
        if (!ModelState.IsValid)
            return View(model);

        var resourceFilter = !string.IsNullOrWhiteSpace(model.Type) || model.MinCapacity.HasValue || model.MaxPrice.HasValue;
        var cards = coworkings
            .Where(c => string.IsNullOrWhiteSpace(model.Search) || c.Name.Contains(model.Search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(c => string.IsNullOrWhiteSpace(model.Address) || c.Address.Contains(model.Address.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(c =>
            {
                var matching = items.Where(r => r.CoworkingId == c.Id && Matches(r, model.Type, model.MinCapacity, model.MaxPrice)).ToList();
                return new CoworkingCard(c, matching.Count, matching.Select(r => (decimal?)r.PricePerHour).Min());
            })
            .Where(c => !resourceFilter || c.ResourceCount > 0);
        model.Items = (model.Sort switch
        {
            "price" => cards.OrderBy(c => c.MinPrice ?? decimal.MaxValue).ThenBy(c => c.Coworking.Name),
            "resources" => cards.OrderByDescending(c => c.ResourceCount).ThenBy(c => c.Coworking.Name),
            "address" => cards.OrderBy(c => c.Coworking.Address).ThenBy(c => c.Coworking.Name),
            _ => cards.OrderBy(c => c.Coworking.Name)
        }).ToList();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id, DateOnly? date, TimeOnly? start, TimeOnly? end,
        string? type, int? minCapacity, decimal? maxPrice, bool onlyFree, CancellationToken ct)
    {
        var coworking = await resources.CoworkingAsync(id, ct);
        var list = await resources.ResourcesAsync(User.IsInRole("Administrator"), ct);
        var openingEnd = TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(
            Math.Min(coworking.ClosingTime.ToTimeSpan().TotalMinutes, coworking.OpeningTime.ToTimeSpan().TotalMinutes + 60)));
        var model = new CoworkingDetailsViewModel
        {
            Coworking = coworking, Date = date ?? DateOnly.FromDateTime(UiText.Now.AddDays(1)),
            Start = start ?? coworking.OpeningTime, End = end ?? openingEnd,
            Type = type, MinCapacity = minCapacity, MaxPrice = maxPrice, OnlyFree = onlyFree
        };
        if (model.Start >= model.End)
            ModelState.AddModelError("", "Время окончания должно быть позже начала в тот же день");
        if (model.Start < coworking.OpeningTime || model.End > coworking.ClosingTime)
            ModelState.AddModelError("", "Выберите интервал в пределах часов работы коворкинга");
        if (minCapacity < 1 || maxPrice < 0)
            ModelState.AddModelError("", "Проверьте вместимость и стоимость");
        if (ModelState.IsValid)
        {
            var busy = await bookings.BusyAsync(model.Date.ToDateTime(model.Start), model.Date.ToDateTime(model.End), ct);
            model.BusyIds = busy.ResourceIds.ToHashSet();
            model.AvailabilityChecked = true;
        }
        model.Resources = list.Where(r => r.CoworkingId == id && Matches(r, type, minCapacity, maxPrice))
            .Where(r => !onlyFree || !model.AvailabilityChecked || (r.IsAvailable && !model.BusyIds.Contains(r.Id)))
            .OrderBy(r => r.Name).ToList();
        return View(model);
    }

    private static bool Matches(ResourceInfo r, string? type, int? capacity, decimal? price) =>
        (string.IsNullOrWhiteSpace(type) || r.Type.Contains(type.Trim(), StringComparison.OrdinalIgnoreCase))
        && (!capacity.HasValue || r.Capacity >= capacity) && (!price.HasValue || r.PricePerHour <= price);
}
