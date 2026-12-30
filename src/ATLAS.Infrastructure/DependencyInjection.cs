using ATLAS.Application.Abstractions;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddDbContext<AtlasDbContext>(o => o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(0)));
        services.AddScoped<IAtlasDbContext>(sp => sp.GetRequiredService<AtlasDbContext>());
        return services;
    }
}
