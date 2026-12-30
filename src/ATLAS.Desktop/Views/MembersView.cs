using ATLAS.Application.Members;
using ATLAS.Desktop.Dialogs;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using ATLAS.Domain.Enums;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class MembersView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    public override string Title => "Members";

    public MembersView()
    {
        (_grid, _view) = Ui.CreateGrid();
        AddSearch(_grid);
        AddButton("Add member", () => { if (new MemberEditDialog().ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync); }, true);
        AddButton("Edit", Edit);
        AddButton("Suspend", () => SetStatus(MemberStatus.Suspended));
        AddButton("Activate", () => SetStatus(MemberStatus.Active));
        AddButton("Close account", () => SetStatus(MemberStatus.Closed));
        _view.DoubleClick += (_, _) => Edit();
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle < 0 || _view.GetRow(e.RowHandle) is not MemberListItem m) return;
            if (m.Status == nameof(MemberStatus.Suspended)) e.Appearance.ForeColor = AppTheme.Warning;
            else if (m.Status == nameof(MemberStatus.Closed)) e.Appearance.ForeColor = AppTheme.TextMuted;
        };
        Compose(_grid);
    }

    private MemberListItem? Selected => _view.GetFocusedRow() as MemberListItem;

    public override async Task RefreshAsync()
    {
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SearchAsync(null));
        Ui.HideColumns(_view, "Id");
        Ui.Caption(_view, "MemberNumber", "Number"); Ui.Caption(_view, "FullName", "Name");
        Ui.Caption(_view, "ActiveLoans", "Active loans"); Ui.Caption(_view, "UnpaidFines", "Unpaid fines");
        Ui.FormatMoney(_view, "UnpaidFines");
        _view.BestFitColumns();
    }

    private void Edit()
    {
        if (Selected is not { } m) return;
        if (new MemberEditDialog(m).ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync);
    }

    private void SetStatus(MemberStatus status) => Ui.Safe(this, async () =>
    {
        if (Selected is not { } m) return;
        if (!Ui.Confirm(this, $"Set {m.FullName} to {status}?")) return;
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SetStatusAsync(m.Id, status));
        if (Ui.Check(this, r)) await RefreshAsync();
    });
}
