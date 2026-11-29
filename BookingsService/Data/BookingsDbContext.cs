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
        // Исторические миграции пока оставлены как есть. Перед следующей миграцией
        // нужно отдельно согласовать передачу таблицы Users новому сервису.
    }
}
