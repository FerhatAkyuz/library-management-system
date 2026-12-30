using ATLAS.Application.Settings;
using ATLAS.Desktop.Dialogs;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Domain.Enums;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Seeding;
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
        if (!Ui.Confirm(this, "Load clearly artificial demo data (books, members, loans)? This only works on an empty catalog.")) return;
        var done = await AppHost.RunAsync(sp => DemoDataSeeder.SeedAsync(sp.GetRequiredService<AtlasDbContext>(), DateTime.UtcNow));
        Ui.Info(this, done ? "Demo data loaded." : "The catalog is not empty; nothing was changed.");
    });
}
