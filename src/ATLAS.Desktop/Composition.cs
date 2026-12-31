using ATLAS.Application.Abstractions;
using ATLAS.Application.Audit;
using ATLAS.Application.Auth;
using ATLAS.Application.Catalog;
using ATLAS.Application.Common;
using ATLAS.Application.Dashboard;
using ATLAS.Application.Fines;
using ATLAS.Application.Intelligence;
using ATLAS.Application.Loans;
using ATLAS.Application.Members;
using ATLAS.Application.Notifications;
using ATLAS.Application.Reservations;
using ATLAS.Application.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop;

public static class Composition
{
    /// <summary>Registers application services (everything except persistence, clock and hasher).</summary>
    public static IServiceCollection AddAtlasServices(this IServiceCollection services)
    {
        services.AddSingleton<SessionContext>();
        services.AddSingleton<ICurrentUser>(sp => sp.GetRequiredService<SessionContext>());
        services.AddScoped<AuditWriter>();
        services.AddScoped<SettingsService>();
        services.AddScoped<AuthService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<MemberService>();
        services.AddScoped<LoanService>();
        services.AddScoped<ReservationService>();
        services.AddScoped<FineService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<AuditQueryService>();
        services.AddScoped<RecommendationService>();
        services.AddScoped<RiskService>();
        services.AddScoped<AssistantService>();
        return services;
    }
}
