using BookingsService.Services;

namespace Coworking.Tests;

public class BookingTimeTests
{
    private readonly BusinessClock _clock = new("Europe/Moscow");

    [Fact]
    public void FutureIntervalWithinOneDay_IsAllowed()
    {
        var start = _clock.Now.Date.AddDays(1).AddHours(10);

        Assert.Null(_clock.ValidateInterval(start, start.AddHours(1)));
    }

    [Fact]
    public void IntervalInPast_IsRejected()
    {
        var start = _clock.Now.Date.AddDays(-1).AddHours(10);

        Assert.NotNull(_clock.ValidateInterval(start, start.AddHours(1)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void EndNotAfterStart_IsRejected(int durationHours)
    {
        var start = _clock.Now.Date.AddDays(1).AddHours(10);

        Assert.NotNull(_clock.ValidateInterval(start, start.AddHours(durationHours)));
    }

    [Fact]
    public void IntervalAcrossMidnight_IsRejected()
    {
        var start = _clock.Now.Date.AddDays(1).AddHours(23);

        Assert.NotNull(_clock.ValidateInterval(start, start.AddHours(2)));
    }
}
