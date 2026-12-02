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
        model.ResourceTypes = await resources.ResourceTypesAsync(ct);
        if (!ModelState.IsValid)
            return View(model);
        try
        {
            var coworkings = await resources.CoworkingsAsync(ct, model.Search,
                model.ResourceTypeId, model.MinCapacity, model.MaxPrice);
            model.Items = coworkings.Select(c => new CoworkingCard(c, c.ResourceCount, c.MinPrice)).ToList();
        }
        catch (ApiException error) when (error.StatusCode == 400)
        {
            ModelState.AddModelError("", error.Message);
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id, DateOnly? date, TimeOnly? start, TimeOnly? end,
        long? resourceTypeId, int? minCapacity, decimal? maxPrice, bool onlyFree, CancellationToken ct)
    {
        var coworking = await resources.CoworkingAsync(id, ct);
        var openingEnd = TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(
            Math.Min(coworking.ClosingTime.ToTimeSpan().TotalMinutes, coworking.OpeningTime.ToTimeSpan().TotalMinutes + 60)));
        var model = new CoworkingDetailsViewModel
        {
            Coworking = coworking, Date = date ?? DateOnly.FromDateTime(UiText.Now.AddDays(1)),
            Start = start ?? coworking.OpeningTime, End = end ?? openingEnd,
            ResourceTypeId = resourceTypeId, ResourceTypes = await resources.ResourceTypesAsync(ct), MinCapacity = minCapacity, MaxPrice = maxPrice, OnlyFree = onlyFree
        };
        if (model.Start >= model.End)
            ModelState.AddModelError("", "Время окончания должно быть позже начала в тот же день");
        if (model.Start < coworking.OpeningTime || model.End > coworking.ClosingTime)
            ModelState.AddModelError("", "Выберите интервал в пределах часов работы коворкинга");
        if (ModelState.IsValid)
        {
            try
            {
                model.Resources = await resources.ResourcesAsync(User.IsInRole("Administrator"), ct,
                    id, resourceTypeId, minCapacity, maxPrice);
            }
            catch (ApiException error) when (error.StatusCode == 400)
            {
                ModelState.AddModelError("", error.Message);
            }
        }
        if (ModelState.IsValid)
        {
            var busy = await bookings.BusyAsync(model.Date.ToDateTime(model.Start), model.Date.ToDateTime(model.End), ct);
            model.BusyIds = busy.ResourceIds.ToHashSet();
            model.AvailabilityChecked = true;
        }
        model.Resources = model.Resources
            .Where(r => !onlyFree || !model.AvailabilityChecked || (r.IsAvailable && !model.BusyIds.Contains(r.Id)))
            .ToList();
        return View(model);
    }

}
