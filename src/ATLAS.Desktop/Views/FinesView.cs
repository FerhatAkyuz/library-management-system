using ATLAS.Application.Fines;
using ATLAS.Desktop.Dialogs;
using ATLAS.Desktop.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class FinesView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    private readonly CheckEdit _openOnly = new() { Text = "Open only", Checked = true, Width = 100, Margin = new Padding(8, 8, 0, 0) };
    public override string Title => "Fines";

    public FinesView()
    {
        (_grid, _view) = Ui.CreateGrid();
        AddSearch(_grid);
        AddButton("Record payment", Pay, primary: true);
        AddButton("Waive", Waive);
        Toolbar.Controls.Add(_openOnly);
        _openOnly.CheckedChanged += (_, _) => Ui.Safe(this, RefreshAsync);
        Compose(_grid);
    }

    public override async Task RefreshAsync()
    {
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<FineService>().ListAsync(_openOnly.Checked));
        Ui.HideColumns(_view, "Id");
        Ui.Caption(_view, "MemberNumber", "Member no"); Ui.Caption(_view, "MemberName", "Member"); Ui.Caption(_view, "CreatedAtUtc", "Created");
        Ui.FormatDate(_view, "CreatedAtUtc");
        foreach (var f in new[] { "Amount", "Paid", "Outstanding" }) Ui.FormatMoney(_view, f);
        _view.BestFitColumns();
    }

    private void Pay()
    {
        if (_view.GetFocusedRow() is not FineListItem f) { Ui.Info(this, "Select a row first."); return; }
        if (f.Outstanding <= 0) { Ui.Info(this, "This fine has no outstanding balance."); return; }
        if (new PayFineDialog(f.Id, f.Outstanding).ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync);
    }

    private void Waive()
    {
        if (_view.GetFocusedRow() is not FineListItem f) { Ui.Info(this, "Select a row first."); return; }
        if (new WaiveFineDialog(f.Id).ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync);
    }
}
