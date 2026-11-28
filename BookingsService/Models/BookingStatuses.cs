namespace BookingsService.Models;

public static class BookingStatuses
{
    public const string Confirmed = "Confirmed";
    public const string InUse = "InUse";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Rejected = "Rejected";

    public static readonly string[] All = [Confirmed, InUse, Completed, Cancelled, Rejected];
}
