using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ATLAS.IntegrationTests;

/// <summary>Runs only when ATLAS_TEST_CONNECTION points at a throwaway SQL Server (CI starts one in Docker).</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ATLAS_TEST_CONNECTION")))
            Skip = "ATLAS_TEST_CONNECTION is not set.";
    }
}

public static class Db
{
    /// <summary>Creates a fresh, uniquely named database with all migrations applied.</summary>
    public static async Task<(AtlasDbContext Ctx, Func<Task> Drop)> CreateAsync()
    {
        var baseCs = Environment.GetEnvironmentVariable("ATLAS_TEST_CONNECTION")!;
        var name = "ATLAS_IT_" + Guid.NewGuid().ToString("N");
        var cs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(baseCs) { InitialCatalog = name }.ConnectionString;
        var ctx = new AtlasDbContext(new DbContextOptionsBuilder<AtlasDbContext>().UseSqlServer(cs).Options);
        await DatabaseInitializer.InitializeAsync(ctx);
        return (ctx, async () => { await ctx.Database.EnsureDeletedAsync(); await ctx.DisposeAsync(); });
    }
}
