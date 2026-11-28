using BookingsService.Data;
using BookingsService.Models;
using Microsoft.EntityFrameworkCore;

namespace BookingsService.Services;

public sealed class BookingStatusService(BookingsDbContext context, BusinessClock clock)
{
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.Now;
        await context.Bookings
            .Where(b => (b.Status == BookingStatuses.Confirmed || b.Status == BookingStatuses.InUse)
                && b.EndTime <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatuses.Completed), cancellationToken);

        await context.Bookings
            .Where(b => b.Status == BookingStatuses.Confirmed && b.StartTime <= now && b.EndTime > now)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatuses.InUse), cancellationToken);
    }
}
