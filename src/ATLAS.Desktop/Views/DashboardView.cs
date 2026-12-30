using ATLAS.Application.Dashboard;
using ATLAS.Application.Notifications;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class KpiCard : PanelControl
{
    private readonly LabelControl _value = new();
    public KpiCard(string caption, Color accent)
    {
        Dock = DockStyle.Fill; Margin = new Padding(0, 0, 12, 12); Padding = new Padding(0);
        var strip = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = accent };
        _value.Dock = DockStyle.Top; _value.AutoSizeMode = LabelAutoSizeMode.None; _value.Height = 52; _value.Padding = new Padding(16, 10, 0, 0);
        _value.Appearance.Font = AppTheme.Font(24, FontStyle.Bold); _value.Appearance.Options.UseFont = true;
        var cap = new LabelControl { Text = caption, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26, Padding = new Padding(16, 0, 0, 0) };
        cap.Appearance.ForeColor = AppTheme.TextMuted; cap.Appearance.Options.UseForeColor = true;
        Controls.Add(cap); Controls.Add(_value); Controls.Add(strip);
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Value { set => _value.Text = value; }
}

public sealed class DashboardView : BaseView
{
    private readonly KpiCard _titles = new("Titles", AppTheme.Blue), _copies = new("Copies", AppTheme.Blue), _avail = new("Available now", AppTheme.Success),
        _members = new("Active members", AppTheme.Violet), _loans = new("Active loans", AppTheme.Blue), _overdue = new("Overdue", AppTheme.Danger),
        _fines = new("Outstanding fines", AppTheme.Warning), _res = new("Open reservations", AppTheme.Violet);
    private readonly ChartControl _perDay = new() { Dock = DockStyle.Fill }, _cats = new() { Dock = DockStyle.Fill };
    private readonly GridControl _activityGrid, _dueGrid, _overdueGrid;
    private readonly GridView _activityView, _dueView, _overdueView;

    public override string Title => "Dashboard";

    public DashboardView()
    {
        (_activityGrid, _activityView) = Ui.CreateGrid();
        (_dueGrid, _dueView) = Ui.CreateGrid();
        (_overdueGrid, _overdueView) = Ui.CreateGrid();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 4 };
        for (var i = 0; i < 4; i++) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 96)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var kpis = new Control[] { _titles, _copies, _avail, _members, _loans, _overdue, _fines, _res };
        for (var i = 0; i < kpis.Length; i++) layout.Controls.Add(kpis[i], i % 4, i / 4);

        layout.Controls.Add(Wrap("Loans per day (last 14 days)", _perDay), 0, 2); layout.SetColumnSpan(layout.GetControlFromPosition(0, 2)!, 2);
        layout.Controls.Add(Wrap("Loans by category", _cats), 2, 2);
        layout.Controls.Add(Wrap("Upcoming returns (3 days)", _dueGrid), 3, 2);
        layout.Controls.Add(Wrap("Recent activity", _activityGrid), 0, 3); layout.SetColumnSpan(layout.GetControlFromPosition(0, 3)!, 2);
        layout.Controls.Add(Wrap("Overdue alerts", _overdueGrid), 2, 3); layout.SetColumnSpan(layout.GetControlFromPosition(2, 3)!, 2);
        Compose(layout);
    }

    private static Control Wrap(string title, Control content)
    {
        var g = new GroupControl { Text = title, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 12) };
        content.Dock = DockStyle.Fill; g.Controls.Add(content);
        return g;
    }

    public override async Task RefreshAsync()
    {
        await AppHost.RunAsync(sp => sp.GetRequiredService<NotificationService>().RefreshOverdueAlertsAsync());
        var k = await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetKpisAsync());
        _titles.Value = k.Titles.ToString("N0"); _copies.Value = k.Copies.ToString("N0"); _avail.Value = k.AvailableCopies.ToString("N0");
        _members.Value = k.ActiveMembers.ToString("N0"); _loans.Value = k.ActiveLoans.ToString("N0"); _overdue.Value = k.OverdueLoans.ToString("N0");
        _fines.Value = k.OutstandingFines.ToString("N2"); _res.Value = k.OpenReservations.ToString("N0");

        var perDay = await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetLoansPerDayAsync(14));
        ChartHelper.Bars(_perDay, "Loans", perDay, AppTheme.Blue);
        var cats = await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetTopCategoriesAsync());
        ChartHelper.Doughnut(_cats, "Categories", cats);

        _dueGrid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetUpcomingReturnsAsync());
        Ui.Caption(_dueView, "MemberName", "Member"); Ui.Caption(_dueView, "DueAtUtc", "Due"); Ui.Caption(_dueView, "DaysLeft", "Days"); Ui.FormatDate(_dueView, "DueAtUtc");
        _overdueGrid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetOverdueAsync());
        Ui.Caption(_overdueView, "MemberName", "Member"); Ui.Caption(_overdueView, "DueAtUtc", "Was due"); Ui.Caption(_overdueView, "DaysLeft", "Days late"); Ui.FormatDate(_overdueView, "DueAtUtc");
        _activityGrid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetRecentActivityAsync());
        Ui.Caption(_activityView, "AtUtc", "When"); Ui.FormatDate(_activityView, "AtUtc", "MM-dd HH:mm");
    }
}

public static class ChartHelper
{
    public static void Bars(ChartControl chart, string name, List<DuePoint> data, Color color, ViewType type = ViewType.Bar)
    {
        chart.Series.Clear();
        var s = new Series(name, type);
        foreach (var p in data) s.Points.Add(new SeriesPoint(p.Label, p.Count));
        chart.Series.Add(s);
        chart.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        if (s.View is BarSeriesView bar) bar.Color = color;
        else if (s.View is LineSeriesView line) line.Color = color;
    }

    public static void Doughnut(ChartControl chart, string name, List<DuePoint> data)
    {
        chart.Series.Clear();
        var s = new Series(name, ViewType.Doughnut);
        foreach (var p in data) s.Points.Add(new SeriesPoint(p.Label, p.Count));
        s.Label.TextPattern = "{A}: {V}";
        chart.Series.Add(s);
        chart.Legend.Visibility = DevExpress.Utils.DefaultBoolean.True;
    }
}
