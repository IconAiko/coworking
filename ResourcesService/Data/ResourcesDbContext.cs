
using Microsoft.EntityFrameworkCore;
using ResourcesService.Models;

namespace ResourcesService.Data;

public class ResourcesDbContext : DbContext
{
    public ResourcesDbContext(
        DbContextOptions<ResourcesDbContext> options)
        : base(options)
    {
    }

    public DbSet<Coworking> Coworkings => Set<Coworking>();

    public DbSet<Resource> Resources => Set<Resource>();

    public DbSet<ResourceType> ResourceTypes => Set<ResourceType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ResourceType>().HasData(
            new ResourceType { Id = 1, Name = "Рабочее место" },
            new ResourceType { Id = 2, Name = "Переговорная" },
            new ResourceType { Id = 3, Name = "Кабинет" },
            new ResourceType { Id = 4, Name = "Конференц-зал" });

        modelBuilder.Entity<Resource>()
            .HasOne(r => r.ResourceType)
            .WithMany()
            .HasForeignKey(r => r.ResourceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Resource>()
            .Property(r => r.PricePerHour)
            .HasPrecision(10, 2);

        // 1:N (Коворкинг/Ресурс)
        modelBuilder.Entity<Coworking>()
            .Property(c => c.OpeningTime)
            .HasConversion(
                time => time.ToTimeSpan(),
                span => TimeOnly.FromTimeSpan(span))
            .HasColumnType("time");

        modelBuilder.Entity<Coworking>()
            .Property(c => c.ClosingTime)
            .HasConversion(
                time => time.ToTimeSpan(),
                span => TimeOnly.FromTimeSpan(span))
            .HasColumnType("time");
    }
}
