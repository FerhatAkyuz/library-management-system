using ATLAS.Application.Catalog;
using ATLAS.Application.Fines;
using ATLAS.Application.Loans;
using ATLAS.Application.Members;
using ATLAS.Desktop.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

/// <summary>Tabular reports with date filter, print preview and PDF / Excel / CSV export.</summary>
public sealed class ReportsView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    private readonly ComboBoxEdit _type = new() { Width = 220, Margin = new Padding(0, 4, 8, 0) };
    private readonly DateEdit _from = new() { Width = 130, Margin = new Padding(0, 4, 8, 0) }, _to = new() { Width = 130, Margin = new Padding(0, 4, 8, 0) };
    public override string Title => "Reports";

    public ReportsView()
    {
        (_grid, _view) = Ui.CreateGrid();
        _type.Properties.Items.AddRange(new[] { "Loan history", "Overdue loans", "Fines", "Members", "Book inventory" });
        _type.Properties.TextEditStyle = TextEditStyles.DisableTextEditor; _type.SelectedIndex = 0;
        _from.Properties.NullValuePrompt = "From date"; _to.Properties.NullValuePrompt = "To date";
        Toolbar.Controls.Add(_type); Toolbar.Controls.Add(_from); Toolbar.Controls.Add(_to);
        AddButton("Run report", () => Ui.Safe(this, RefreshAsync), true);
        AddButton("Print preview", () => _grid.ShowPrintPreview());
        AddButton("Export PDF", () => Export("pdf"));
        AddButton("Export Excel", () => Export("xlsx"));
        AddButton("Export CSV", () => Export("csv"));
        Compose(_grid);
    }

    public override async Task RefreshAsync()
    {
        DateTime? from = _from.EditValue as DateTime?, to = _to.EditValue is DateTime t ? t.Date.AddDays(1) : null;
        switch (_type.SelectedIndex)
        {
            case 0:
            case 1:
                var loans = await AppHost.RunAsync(sp => sp.GetRequiredService<LoanService>().ListAsync(false, null));
                loans = loans.Where(l => (from is null || l.LoanedAtUtc >= from.Value.ToUniversalTime()) && (to is null || l.LoanedAtUtc < to.Value.ToUniversalTime())).ToList();
                if (_type.SelectedIndex == 1) loans = loans.Where(l => l.IsOverdue).ToList();
                _grid.DataSource = loans; break;
            case 2:
                var fines = await AppHost.RunAsync(sp => sp.GetRequiredService<FineService>().ListAsync(false));
                _grid.DataSource = fines.Where(f => (from is null || f.CreatedAtUtc >= from.Value.ToUniversalTime()) && (to is null || f.CreatedAtUtc < to.Value.ToUniversalTime())).ToList(); break;
            case 3: _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SearchAsync(null)); break;
            default: _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().SearchAsync(null, true)); break;
        }
        Ui.HideColumns(_view, "Id");
        foreach (var d in new[] { "LoanedAtUtc", "DueAtUtc", "ReturnedAtUtc", "CreatedAtUtc" }) Ui.FormatDate(_view, d);
        foreach (var m in new[] { "Amount", "Paid", "Outstanding", "UnpaidFines" }) Ui.FormatMoney(_view, m);
        _view.BestFitColumns();
    }

    private void Export(string kind)
    {
        if (_view.RowCount == 0) { Ui.Info(this, "Run a report with at least one row first."); return; }
        using var dlg = new SaveFileDialog { Filter = $"{kind.ToUpperInvariant()} file|*.{kind}", FileName = $"ATLAS-{_type.Text.Replace(' ', '-')}-{DateTime.Now:yyyyMMdd}.{kind}" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        switch (kind)
        {
            case "pdf": _view.ExportToPdf(dlg.FileName); break;
            case "xlsx": _view.ExportToXlsx(dlg.FileName); break;
            default: _view.ExportToCsv(dlg.FileName); break;
        }
        Ui.Info(this, "Exported to " + dlg.FileName);
    }
}
