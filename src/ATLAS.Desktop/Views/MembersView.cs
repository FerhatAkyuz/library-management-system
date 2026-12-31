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
        AddButton("Risk and picks (AI)", Insight);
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
        if (Selected is not { } m) { Ui.Info(this, "Select a row first."); return; }
        if (new MemberEditDialog(m).ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync);
    }

    private void Insight() => Ui.Safe(this, async () =>
    {
        if (Selected is not { } m) { Ui.Info(this, "Select a row first."); return; }
        var risk = await AppHost.RunAsync(sp => sp.GetRequiredService<ATLAS.Application.Intelligence.RiskService>().ForMemberAsync(m.Id));
        var recs = await AppHost.RunAsync(sp => sp.GetRequiredService<ATLAS.Application.Intelligence.RecommendationService>().ForMemberAsync(m.Id, 5));
        var text = $"{m.FullName} ({m.MemberNumber})\n\nLate-return risk: {risk?.Level} ({risk?.Score})\n{risk?.Explanation}\n\nSuggested reading:\n"
                   + (recs.Count == 0 ? "(none)" : string.Join("\n", recs.Select((r, i) => $"{i + 1}. {r.Title} - {r.Authors}")));
        Ui.Info(this, text);
    });

    private void SetStatus(MemberStatus status) => Ui.Safe(this, async () =>
    {
        if (Selected is not { } m) { Ui.Info(this, "Select a row first."); return; }
        if (!Ui.Confirm(this, $"Set {m.FullName} to {status}?")) return;
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SetStatusAsync(m.Id, status));
        if (Ui.Check(this, r)) await RefreshAsync();
    });
}
