using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using ATLAS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Infrastructure.Seeding;

public static class DatabaseInitializer
{
    /// <summary>Applies pending migrations and ensures the fixed reference data (roles) exists. Idempotent.</summary>
    public static async Task InitializeAsync(AtlasDbContext db, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);
        var existing = await db.Roles.Select(r => r.Name).ToListAsync(ct);
        foreach (var name in RoleNames.All.Where(n => !existing.Contains(n)))
            db.Roles.Add(new Role { Name = name });
        await db.SaveChangesAsync(ct);
    }
}
