using System.Net;
using System.Net.Http.Json;
using BookingsService.Models;
using BookingsService.Services;
using Microsoft.AspNetCore.Http;

namespace Coworking.Tests;

public class BookingValidationTests
{
    private readonly BusinessClock _clock = new("Europe/Moscow");
    private DateTime Tomorrow => _clock.Now.Date.AddDays(1);

    [Fact]
    public async Task FreeResourceWithinWorkingHours_IsAllowed()
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        var service = CreateService(context);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(10), Tomorrow.AddHours(11));

        Assert.Null(error);
    }

    [Fact]
    public async Task MissingResource_IsRejected()
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        var service = CreateService(context, missing: true);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(10), Tomorrow.AddHours(11));

        Assert.NotNull(error);
        Assert.Equal(404, error.StatusCode);
    }

    [Fact]
    public async Task HiddenResource_IsRejected()
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        var service = CreateService(context, available: false);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(10), Tomorrow.AddHours(11));

        Assert.NotNull(error);
        Assert.Equal(409, error.StatusCode);
    }

    [Theory]
    [InlineData(8, 10)]
    [InlineData(17, 19)]
    public async Task OutsideWorkingHours_IsRejected(int startHour, int endHour)
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        var service = CreateService(context);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(startHour), Tomorrow.AddHours(endHour));

        Assert.NotNull(error);
        Assert.Equal(400, error.StatusCode);
    }

    [Theory]
    [InlineData(BookingStatuses.Confirmed)]
    [InlineData(BookingStatuses.InUse)]
    public async Task OverlapWithActiveBooking_IsRejected(string status)
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        context.Bookings.Add(ExistingBooking(status));
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(11), Tomorrow.AddHours(13));

        Assert.NotNull(error);
        Assert.Equal(409, error.StatusCode);
    }

    [Fact]
    public async Task CancelledBooking_DoesNotBlockResource()
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        context.Bookings.Add(ExistingBooking(BookingStatuses.Cancelled));
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(10), Tomorrow.AddHours(12));

        Assert.Null(error);
    }

    [Theory]
    [InlineData(9, 10)]
    [InlineData(12, 13)]
    public async Task AdjacentBookings_AreAllowed(int startHour, int endHour)
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        context.Bookings.Add(ExistingBooking(BookingStatuses.Confirmed));
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var error = await service.ValidateAsync(1, Tomorrow.AddHours(startHour), Tomorrow.AddHours(endHour));

        Assert.Null(error);
    }

    [Fact]
    public async Task EditingBooking_DoesNotOverlapWithItself()
    {
        using var database = new TestDatabase();
        using var context = database.CreateBookingsContext();
        var booking = ExistingBooking(BookingStatuses.Confirmed);
        context.Bookings.Add(booking);
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var error = await service.ValidateAsync(1, booking.StartTime, booking.EndTime, booking.Id);

        Assert.Null(error);
    }

    private Booking ExistingBooking(string status) => new()
    {
        ClientId = 1,
        ResourceId = 1,
        StartTime = Tomorrow.AddHours(10),
        EndTime = Tomorrow.AddHours(12),
        Status = status
    };

    private BookingValidationService CreateService(
        BookingsService.Data.BookingsDbContext context, bool available = true, bool missing = false)
    {
        return new(context, new ResourceClientFactory(available, missing), _clock, new HttpContextAccessor());
    }

    private sealed class ResourceClientFactory(bool available, bool missing) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new ResourceHandler(available, missing))
        {
            BaseAddress = new Uri("http://resources.test")
        };
    }

    private sealed class ResourceHandler(bool available, bool missing) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = missing
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new ResourceInfo
                    {
                        Id = 1,
                        CoworkingId = 1,
                        IsAvailable = available,
                        OpeningTime = new TimeOnly(9, 0),
                        ClosingTime = new TimeOnly(18, 0)
                    })
                };
            return Task.FromResult(response);
        }
    }
}
