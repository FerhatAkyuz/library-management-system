using ATLAS.Application.Auth;
using ATLAS.Application.Catalog;
using ATLAS.Application.Common;
using ATLAS.Application.Dashboard;
using ATLAS.Application.Fines;
using ATLAS.Application.Loans;
using ATLAS.Application.Members;
using ATLAS.Application.Reservations;
using ATLAS.Application.Settings;
using ATLAS.Application.Abstractions;
using ATLAS.Desktop.Forms;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using ATLAS.Infrastructure;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Seeding;
using DevExpress.XtraEditors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSettings.EnableFormSkins();
        WindowsFormsSettings.DefaultFont = AppTheme.Font(9.5f);
        AppTheme.Apply(AppSettingsStore.LoadDark());
        System.Windows.Forms.Application.ThreadException += (_, e) =>
            XtraMessageBox.Show("An unexpected error occurred:\n" + e.Exception.Message, "ATLAS", MessageBoxButtons.OK, MessageBoxIcon.Error);

        var connection = ResolveConnectionString();
        if (connection is null)
        {
            XtraMessageBox.Show(
                "No database connection is configured.\n\nRun scripts\\start-sql.ps1 (Docker) once, or set the ATLAS_CONNECTION environment variable.\nSee README.md > Database setup.",
                "ATLAS", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var services = new ServiceCollection();
        services.AddInfrastructure(connection);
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
        services.AddScoped<ATLAS.Application.Notifications.NotificationService>();
        services.AddScoped<ATLAS.Application.Audit.AuditQueryService>();
        AppHost.Services = services.BuildServiceProvider();

        try
        {
            using var scope = AppHost.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AtlasDbContext>();
            DatabaseInitializer.InitializeAsync(db).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show("Could not connect to or prepare the database.\n\n" + ex.Message +
                "\n\nIs the SQL Server container running? (docker ps)", "ATLAS", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var hasUsers = AppHost.RunAsync(sp => sp.GetRequiredService<AuthService>().HasAnyUserAsync()).GetAwaiter().GetResult();
        if (!hasUsers && new SetupForm().ShowDialog() != DialogResult.OK) return;

        while (true)
        {
            if (new LoginForm().ShowDialog() != DialogResult.OK) return;
            var main = new MainForm();
            if (main.ShowDialog() != DialogResult.Retry) return; // Retry = sign out
        }
    }

    /// <summary>Order: ATLAS_CONNECTION env var, then %AppData%\ATLAS\appsettings.Local.json, then appsettings.json (placeholder, ignored).</summary>
    private static string? ResolveConnectionString()
    {
        var env = Environment.GetEnvironmentVariable("ATLAS_CONNECTION");
        if (!string.IsNullOrWhiteSpace(env)) return env;

        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ATLAS", "appsettings.Local.json");
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile(local, optional: true)
            .Build();
        var cs = config.GetConnectionString("Atlas");
        return string.IsNullOrWhiteSpace(cs) || cs.Contains("SET_VIA") ? null : cs;
    }
}
