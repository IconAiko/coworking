using Microsoft.EntityFrameworkCore;
using BookingsService.Models;

namespace BookingsService.Data;

public class BookingsDbContext : DbContext
{
    public BookingsDbContext(
        DbContextOptions<BookingsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Пользователи находятся в GatewayService; бронь хранит только ClientId.
        // Сохраняем существующий индекс после удаления связи с моделью Client.
        modelBuilder.Entity<Booking>()
            .HasIndex(b => b.ClientId);
    }
}
