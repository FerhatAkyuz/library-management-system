using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ATLAS.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef`. The connection string comes from ATLAS_CONNECTION; no credentials are stored in source.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AtlasDbContext>
{
    public AtlasDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ATLAS_CONNECTION")
                 ?? "Server=localhost,1433;Database=ATLAS;Trusted_Connection=False;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<AtlasDbContext>().UseSqlServer(cs).Options;
        return new AtlasDbContext(options);
    }
}
