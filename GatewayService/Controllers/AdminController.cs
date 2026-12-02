using GatewayService.Services;
using GatewayService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

[Authorize(Roles = "Administrator")]
public class AdminController(ResourcesApiClient resources, BookingsApiClient bookings, UsersService users) : WebController
{
    [HttpGet]
    public async Task<IActionResult> Bookings(BookingsListViewModel model, CancellationToken ct)
    {
        model.IsAdmin = true;
        if (model.ClientId <= 0 || (model.Status != null && !UiText.Statuses.Contains(model.Status))
            || (model.From.HasValue && model.To.HasValue && model.From > model.To) || model.To == DateOnly.MaxValue)
            ModelState.AddModelError("", "Проверьте фильтры бронирований");
        if (ModelState.IsValid)
            model.Bookings = await bookings.AllAsync(model, ct);
        model.Resources = (await resources.ResourcesAsync(true, ct)).ToDictionary(r => r.Id);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Schedule(long resourceId, DateOnly? date, bool includeCancelled, CancellationToken ct)
    {
        var resource = await resources.ResourceAsync(resourceId, true, ct);
        var day = date ?? DateOnly.FromDateTime(UiText.Now);
        var rows = await bookings.ScheduleAsync(resourceId, day, includeCancelled, ct);
        return View(new ScheduleViewModel
        {
            Resource = resource, Date = day, IncludeCancelled = includeCancelled,
            List = new BookingsListViewModel
            {
                IsAdmin = true, Bookings = rows, Resources = new Dictionary<long, ResourceInfo> { [resource.Id] = resource }
            }
        });
    }

    [HttpGet]
    public async Task<IActionResult> Coworking(long? id, CancellationToken ct)
    {
        var form = new CoworkingForm();
        if (id.HasValue)
        {
            var item = await resources.CoworkingAsync(id.Value, ct);
            form = new CoworkingForm
            {
                Id = item.Id, Name = item.Name, Address = item.Address, ContactPhone = item.ContactPhone,
                Description = item.Description, OpeningTime = item.OpeningTime, ClosingTime = item.ClosingTime
            };
        }
        return View("CoworkingForm", form);
    }

    [HttpPost]
    public async Task<IActionResult> Coworking(CoworkingForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await resources.SaveCoworkingAsync(form, ct);
                TempData["Message"] = "Коворкинг сохранён";
                return form.Id.HasValue ? RedirectToAction("Details", "Catalog", new { id = form.Id })
                    : RedirectToAction("Index", "Catalog");
            }
            catch (ApiException error) { ModelState.AddModelError("", error.Message); }
        }
        return View("CoworkingForm", form);
    }

    [HttpGet]
    public async Task<IActionResult> Resource(long? id, long? coworkingId, CancellationToken ct)
    {
        var form = new ResourceForm { CoworkingId = coworkingId ?? 0 };
        if (id.HasValue)
        {
            var item = await resources.ResourceAsync(id.Value, true, ct);
            form.Id = item.Id; form.CoworkingId = item.CoworkingId;
            form.Name = item.Name; form.ResourceTypeId = item.ResourceTypeId; form.Description = item.Description;
            form.Capacity = item.Capacity; form.PricePerHour = item.PricePerHour;
        }
        form.Coworkings = await resources.CoworkingsAsync(ct);
        form.ResourceTypes = await resources.ResourceTypesAsync(ct);
        return View("ResourceForm", form);
    }

    [HttpPost]
    public async Task<IActionResult> Resource(ResourceForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await resources.SaveResourceAsync(form, ct);
                TempData["Message"] = "Ресурс сохранён";
                return RedirectToAction("Details", "Catalog", new { id = form.CoworkingId });
            }
            catch (ApiException error) { ModelState.AddModelError("", error.Message); }
        }
        form.Coworkings = await resources.CoworkingsAsync(ct);
        form.ResourceTypes = await resources.ResourceTypesAsync(ct);
        return View("ResourceForm", form);
    }

    [HttpPost]
    public async Task<IActionResult> Visibility(long id, long coworkingId, bool isAvailable, CancellationToken ct)
    {
        try
        {
            await resources.VisibilityAsync(id, isAvailable, ct);
            TempData["Message"] = isAvailable ? "Ресурс отображается в каталоге" : "Ресурс скрыт";
        }
        catch (ApiException error) { TempData["Error"] = error.Message; }
        return RedirectToAction("Details", "Catalog", new { id = coworkingId });
    }

    [HttpGet]
    public async Task<IActionResult> Users(string? search, string? role, CancellationToken ct)
    {
        ViewBag.Search = search;
        ViewBag.Role = role;
        var result = await users.GetAllAsync(search, role, ct);
        return View(result);
    }
}
