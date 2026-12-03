using BookingsService.Data;
using GatewayService.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Tests;

internal sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public TestDatabase()
    {
        _connection.Open();
    }

    public BookingsDbContext CreateBookingsContext()
    {
        var options = new DbContextOptionsBuilder<BookingsDbContext>()
            .UseSqlite(_connection)
            .Options;
        var context = new BookingsDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    public GatewayDbContext CreateGatewayContext()
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseSqlite(_connection)
            .Options;
        var context = new GatewayDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    public void Dispose() => _connection.Dispose();
}
