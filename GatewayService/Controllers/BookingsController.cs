using System.Security.Claims;
using GatewayService.Services;
using GatewayService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

[Authorize(Roles = "Client,Administrator")]
public class BookingsController(BookingsApiClient bookings, ResourcesApiClient resources) : WebController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.IsInRole("Administrator"))
            return RedirectToAction("Bookings", "Admin");
        var clientId = long.Parse(User.FindFirstValue("sub")!);
        return View(new BookingsListViewModel
        {
            Bookings = await bookings.ForClientAsync(clientId, ct),
            Resources = (await resources.ResourcesAsync(false, ct)).ToDictionary(r => r.Id)
        });
    }

    [HttpGet]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> Create(long resourceId, DateOnly? date, TimeOnly? start, TimeOnly? end, CancellationToken ct)
    {
        var resource = await resources.ResourceAsync(resourceId, false, ct);
        var form = new BookingForm
        {
            ResourceId = resource.Id, CoworkingId = resource.CoworkingId,
            Date = date ?? DateOnly.FromDateTime(UiText.Now.AddDays(1)),
            Start = start ?? resource.OpeningTime, End = end ?? resource.ClosingTime
        };
        await LoadFormAsync(form, ct, resource);
        return View("Form", form);
    }

    [HttpPost]
    [Authorize(Roles = "Client")]
    public async Task<IActionResult> Create(BookingForm form, CancellationToken ct)
    {
        form.Id = 0;
        return await SaveFormAsync(form, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(long id, CancellationToken ct)
    {
        var booking = await bookings.BookingAsync(id, ct);
        var form = new BookingForm
        {
            Id = booking.Id, ResourceId = booking.ResourceId,
            Date = DateOnly.FromDateTime(booking.StartTime),
            Start = TimeOnly.FromDateTime(booking.StartTime), End = TimeOnly.FromDateTime(booking.EndTime)
        };
        await LoadFormAsync(form, ct);
        return View("Form", form);
    }

    [HttpPost]
    public Task<IActionResult> Edit(BookingForm form, CancellationToken ct) => SaveFormAsync(form, ct);

    private async Task<IActionResult> SaveFormAsync(BookingForm form, CancellationToken ct)
    {
        if (form.Date == default || form.Start >= form.End)
            ModelState.AddModelError("", "Укажите дату и корректный интервал в пределах одного дня");
        if (ModelState.IsValid)
        {
            try
            {
                await bookings.SaveAsync(form, ct);
                TempData["Message"] = form.Id == 0 ? "Бронирование создано" : "Бронирование изменено";
                return User.IsInRole("Administrator") ? RedirectToAction("Bookings", "Admin") : RedirectToAction(nameof(Index));
            }
            catch (ApiException error) { ModelState.AddModelError("", error.Message); }
        }
        await LoadFormAsync(form, ct);
        return View("Form", form);
    }

    private async Task LoadFormAsync(BookingForm form, CancellationToken ct, ResourceInfo? resource = null)
    {
        resource ??= await resources.ResourceAsync(form.ResourceId, User.IsInRole("Administrator"), ct);
        form.CoworkingId = resource.CoworkingId;
        form.CoworkingName = resource.CoworkingName;
        form.Resources = await resources.ResourcesAsync(false, ct, coworkingId: form.CoworkingId);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        try
        {
            await bookings.CancelAsync(id, ct);
            TempData["Message"] = "Бронирование отменено";
        }
        catch (ApiException error) { TempData["Error"] = error.Message; }
        return User.IsInRole("Administrator") ? RedirectToAction("Bookings", "Admin") : RedirectToAction(nameof(Index));
    }
}
