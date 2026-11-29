using GatewayService.Models;
using Microsoft.EntityFrameworkCore;

namespace GatewayService.Data;

public class GatewayDbContext : DbContext
{
    public GatewayDbContext(DbContextOptions<GatewayDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Administrator> Administrators => Set<Administrator>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Пользователи всех ролей хранятся в существующей таблице Users
        modelBuilder.Entity<User>().ToTable("Users");

        modelBuilder.Entity<User>()
            .HasDiscriminator(u => u.Role)
            .HasValue<Client>("Client")
            .HasValue<Administrator>("Administrator");

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();
    }
}
