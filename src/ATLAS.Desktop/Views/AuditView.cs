using ATLAS.Application.Audit;
using ATLAS.Desktop.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class AuditView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    private readonly DateEdit _from = new() { Width = 130, Margin = new Padding(0, 4, 8, 0) }, _to = new() { Width = 130, Margin = new Padding(0, 4, 8, 0) };
    public override string Title => "Audit log";

    public AuditView()
    {
        (_grid, _view) = Ui.CreateGrid();
        _from.Properties.NullValuePrompt = "From"; _to.Properties.NullValuePrompt = "To";
        Toolbar.Controls.Add(_from); Toolbar.Controls.Add(_to);
        AddButton("Apply filter", () => Ui.Safe(this, RefreshAsync), true);
        AddSearch(_grid);
        Compose(_grid);
    }

    public override async Task RefreshAsync()
    {
        DateTime? from = _from.EditValue is DateTime f ? DateTime.SpecifyKind(f.Date, DateTimeKind.Local).ToUniversalTime() : null;
        DateTime? to = _to.EditValue is DateTime t ? DateTime.SpecifyKind(t.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime() : null;
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<AuditQueryService>().ListAsync(from, to, null));
        Ui.HideColumns(_view, "Id");
        Ui.Caption(_view, "OccurredAtUtc", "When (UTC)"); Ui.Caption(_view, "EntityType", "Entity"); Ui.Caption(_view, "EntityId", "Entity id");
        Ui.FormatDate(_view, "OccurredAtUtc", "yyyy-MM-dd HH:mm:ss");
        _view.BestFitColumns();
    }
}
