using ATLAS.Desktop.Infrastructure;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Infrastructure;

public static class DemoData
{
    /// <summary>Loads demo data after confirmation and shows the one-time demo account passwords. Returns true when data was loaded.</summary>
    public static async Task<bool> OfferAsync(IWin32Window owner, string question)
    {
        if (!Ui.Confirm(owner, question)) return false;
        var accounts = await AppHost.RunAsync(sp => DemoDataSeeder.SeedWithAccountsAsync(sp.GetRequiredService<AtlasDbContext>(), DateTime.UtcNow));
        if (accounts is null) { Ui.Info(owner, "The catalog is not empty; nothing was changed."); return false; }
        var lines = accounts.Select(a => $"{a.Role}:  {a.Username}  /  {a.Password}");
        Ui.Info(owner, "Demo data loaded: 30 books, 20 members, loans, returns and a fine.\n\n"
            + "Demo accounts (shown only once, write them down):\n" + string.Join("\n", lines)
            + "\n\nYour own administrator account is unchanged.");
        return true;
    }
}
