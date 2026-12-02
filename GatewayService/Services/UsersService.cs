using GatewayService.Controllers;
using GatewayService.Data;
using GatewayService.Models;
using Microsoft.EntityFrameworkCore;

namespace GatewayService.Services;

public class UsersService(GatewayDbContext context)
{
    public Task<List<UserResponse>> GetAllAsync(string? search, string? role, CancellationToken ct)
    {
        var query = context.Users.AsNoTracking();
        if (role is "Client" or "Administrator")
            query = query.Where(u => u.Role == role);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || u.Email.Contains(term));
        }
        return Project(query.OrderBy(u => u.Id)).ToListAsync(ct);
    }

    public Task<UserResponse?> GetByIdAsync(long id, CancellationToken ct) =>
        Project(context.Users.AsNoTracking().Where(u => u.Id == id)).FirstOrDefaultAsync(ct);

    private static IQueryable<UserResponse> Project(IQueryable<User> query) => query.Select(u => new UserResponse
    {
        Id = u.Id,
        FullName = u.FullName,
        Email = u.Email,
        Role = u.Role,
        RegisteredAt = DateTime.SpecifyKind(u.RegisteredAt, DateTimeKind.Utc),
        ContactPhone = u is Client ? ((Client)u).ContactPhone : null,
        Position = u is Administrator ? ((Administrator)u).Position : null
    });
}
