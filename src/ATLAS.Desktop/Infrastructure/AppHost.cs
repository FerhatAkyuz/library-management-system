using ATLAS.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Infrastructure;

/// <summary>Gives views a fresh DI scope (and therefore a fresh DbContext) per operation, so data is never stale.</summary>
public static class AppHost
{
    public static IServiceProvider Services { get; set; } = null!;
    public static SessionContext Session => Services.GetRequiredService<SessionContext>();

    public static async Task<T> RunAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = Services.CreateScope();
        return await work(scope.ServiceProvider);
    }

    public static async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = Services.CreateScope();
        await work(scope.ServiceProvider);
    }
}
