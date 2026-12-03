using BookingsService.Models;
using BookingsService.Services;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Tests;

public class BookingStatusTests
{
    [Theory]
    [InlineData(BookingStatuses.Confirmed, -1, 1, BookingStatuses.InUse)]
    [InlineData(BookingStatuses.Confirmed, -2, -1, BookingStatuses.Completed)]
    [InlineData(BookingStatuses.InUse, -2, -1, BookingStatuses.Completed)]
    [InlineData(BookingStatuses.Confirmed, 1, 2, BookingStatuses.Confirmed)]
    [InlineData(BookingStatuses.Cancelled, -2, -1, BookingStatuses.Cancelled)]
    public async Task Refresh_UpdatesStatusAccordingToTime(
        string initialStatus, int startOffsetHours, int endOffsetHours, string expectedStatus)
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        var clock = new BusinessClock("Europe/Moscow");
        var now = clock.Now;
        var booking = new Booking
        {
            ClientId = 1,
            ResourceId = 1,
            StartTime = now.AddHours(startOffsetHours),
            EndTime = now.AddHours(endOffsetHours),
            Status = initialStatus
        };
        context.Bookings.Add(booking);
        await context.SaveChangesAsync();
        var service = new BookingStatusService(context, clock);

        await service.RefreshAsync();

        var saved = await context.Bookings.AsNoTracking().SingleAsync();
        Assert.Equal(expectedStatus, saved.Status);
    }
}
