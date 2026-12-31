using ATLAS.Application.Settings;
using ATLAS.Desktop.Dialogs;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Domain.Enums;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class SettingRow
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class SettingsView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    public override string Title => "Settings";

    public SettingsView()
    {
        (_grid, _view) = Ui.CreateGrid();
        _view.OptionsBehavior.Editable = true;
        AddButton("Save changes", Save, primary: true);
        if (AppHost.Session.IsInRole(RoleNames.Administrator))
        {
            AddButton("Create user", () => new CreateUserDialog().ShowDialog(this));
            AddButton("Load demo data", LoadDemo);
            AddButton("Reset and reload demo data", ResetDemo);
        }
        Compose(_grid);
    }

    public override async Task RefreshAsync()
    {
        var all = await AppHost.RunAsync(sp => sp.GetRequiredService<SettingsService>().GetAllAsync());
        _grid.DataSource = all.Select(kv => new SettingRow { Key = kv.Key, Value = kv.Value }).ToList();
        if (_view.Columns.ColumnByFieldName("Key") is { } key) key.OptionsColumn.AllowEdit = false;
        _view.BestFitColumns();
    }

    private void Save() => Ui.Safe(this, async () =>
    {
        _view.CloseEditor(); _view.UpdateCurrentRow();
        var rows = (List<SettingRow>)_grid.DataSource;
        foreach (var r in rows)
        {
            var res = await AppHost.RunAsync(sp => sp.GetRequiredService<SettingsService>().SetAsync(r.Key, r.Value));
            if (!Ui.Check(this, res)) return;
        }
        Ui.Info(this, "Settings saved.");
    });

    private void LoadDemo() => Ui.Safe(this, async () =>
    {
        await DemoData.OfferAsync(this, "Load clearly artificial demo data (books, members, loans, demo staff accounts)? This only works on an empty catalog.");
    });

    private void ResetDemo() => Ui.Safe(this, async () =>
    {
        if (!Ui.Confirm(this, "This DELETES all books, members, loans, fines, reservations and notifications, then loads fresh demo data. User accounts and settings are kept. Continue?")) return;
        if (!Ui.Confirm(this, "Are you sure? This cannot be undone.")) return;
        await AppHost.RunAsync(sp => ATLAS.Infrastructure.Seeding.DemoDataSeeder.ResetAsync(sp.GetRequiredService<ATLAS.Infrastructure.Persistence.AtlasDbContext>()));
        await DemoData.OfferAsync(this, "Library data cleared. Load the demo data now?");
    });
}
