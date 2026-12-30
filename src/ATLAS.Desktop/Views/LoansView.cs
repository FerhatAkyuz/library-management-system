using ATLAS.Application.Loans;
using ATLAS.Application.Members;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class LoansView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    private readonly LookUpEdit _member = new() { Width = 260, Margin = new Padding(0, 4, 8, 0) };
    private readonly TextEdit _barcode = new() { Width = 170, Margin = new Padding(0, 4, 8, 0) };
    private readonly CheckEdit _activeOnly = new() { Text = "Active only", Checked = true, Width = 100, Margin = new Padding(8, 8, 0, 0) };

    public override string Title => "Loans and returns";

    public LoansView()
    {
        (_grid, _view) = Ui.CreateGrid();
        _member.Properties.NullText = ""; _member.Properties.NullValuePrompt = "Select member";
        _member.Properties.DisplayMember = "FullName"; _member.Properties.ValueMember = "Id";
        _member.Properties.Columns.Add(new LookUpColumnInfo("MemberNumber", "No", 70));
        _member.Properties.Columns.Add(new LookUpColumnInfo("FullName", "Name", 180));
        _member.Properties.SearchMode = SearchMode.AutoComplete; _member.Properties.AutoSearchColumnIndex = 1;
        _barcode.Properties.NullValuePrompt = "Copy barcode";
        _barcode.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Checkout(); } };

        Toolbar.Controls.Add(_member); Toolbar.Controls.Add(_barcode);
        AddButton("Check out", Checkout, primary: true);
        AddButton("Return", Return);
        AddButton("Renew", Renew);
        AddSearch(_grid);
        Toolbar.Controls.Add(_activeOnly);
        _activeOnly.CheckedChanged += (_, _) => Ui.Safe(this, RefreshAsync);
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && _view.GetRow(e.RowHandle) is LoanListItem l && l.IsOverdue) { e.Appearance.ForeColor = AppTheme.Danger; e.Appearance.Options.UseForeColor = true; }
        };
        Compose(_grid);
    }

    private LoanListItem? Selected => _view.GetFocusedRow() as LoanListItem;

    public override async Task RefreshAsync()
    {
        var members = await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SearchAsync(null));
        _member.Properties.DataSource = members.Where(m => m.Status == "Active").ToList();
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<LoanService>().ListAsync(_activeOnly.Checked, null));
        Ui.HideColumns(_view, "Id");
        Ui.Caption(_view, "MemberNumber", "Member no"); Ui.Caption(_view, "MemberName", "Member");
        Ui.Caption(_view, "LoanedAtUtc", "Loaned"); Ui.Caption(_view, "DueAtUtc", "Due"); Ui.Caption(_view, "ReturnedAtUtc", "Returned");
        Ui.Caption(_view, "IsOverdue", "Overdue"); Ui.Caption(_view, "RenewalCount", "Renewals");
        Ui.FormatDate(_view, "LoanedAtUtc"); Ui.FormatDate(_view, "DueAtUtc"); Ui.FormatDate(_view, "ReturnedAtUtc");
        _view.BestFitColumns();
    }

    private void Checkout() => Ui.Safe(this, async () =>
    {
        if (_member.EditValue is not int memberId) { Ui.Error(this, "Select a member first."); return; }
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<LoanService>().CheckoutAsync(_barcode.Text, memberId));
        if (!Ui.Check(this, r)) return;
        _barcode.Text = ""; _barcode.Focus();
        await RefreshAsync();
    });

    private void Return() => Ui.Safe(this, async () =>
    {
        var code = _barcode.Text.Trim();
        if (code.Length == 0 && Selected is { ReturnedAtUtc: null } sel) code = sel.Barcode;
        if (code.Length == 0) { Ui.Error(this, "Type a barcode or select an active loan."); return; }
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<LoanService>().ReturnAsync(code));
        if (!Ui.Check(this, r)) return;
        var o = r.Value!;
        var msg = $"'{o.Title}' returned by {o.MemberName}.";
        if (o.FineAmount > 0) msg += $"\nLate fine created: {o.FineAmount:N2}";
        if (o.ReservationActivated) msg += "\nThe copy is now held for the next reservation.";
        Ui.Info(this, msg);
        _barcode.Text = "";
        await RefreshAsync();
    });

    private void Renew() => Ui.Safe(this, async () =>
    {
        if (Selected is not { ReturnedAtUtc: null } l) { Ui.Error(this, "Select an active loan."); return; }
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<LoanService>().RenewAsync(l.Id));
        if (Ui.Check(this, r)) await RefreshAsync();
    });
}
