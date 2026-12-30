using ATLAS.Application.Dashboard;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

/// <summary>Descriptive analytics over real loan history. No predictions or invented figures.</summary>
public sealed class AnalyticsView : BaseView
{
    private readonly ChartControl _monthly = new(), _daily = new(), _books = new(), _cats = new();
    public override string Title => "Analytics";

    public AnalyticsView()
    {
        var note = new LabelControl { Text = "Descriptive statistics computed from the loan history stored in the database.", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 24 };
        note.Appearance.ForeColor = AppTheme.TextMuted; note.Appearance.Options.UseForeColor = true;
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        t.Controls.Add(Wrap("Loans per month (last 6 months)", _monthly), 0, 0);
        t.Controls.Add(Wrap("Loans per day (last 30 days)", _daily), 1, 0);
        t.Controls.Add(Wrap("Most borrowed titles", _books), 0, 1);
        t.Controls.Add(Wrap("Loans by category", _cats), 1, 1);
        var host = new Panel { Dock = DockStyle.Fill };
        host.Controls.Add(t); host.Controls.Add(note);
        Compose(host);
    }

    private static Control Wrap(string title, Control c)
    {
        var g = new GroupControl { Text = title, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 12) };
        c.Dock = DockStyle.Fill; g.Controls.Add(c); return g;
    }

    public override async Task RefreshAsync()
    {
        ChartHelper.Bars(_monthly, "Loans", await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetLoansPerMonthAsync(6)), AppTheme.Blue);
        ChartHelper.Bars(_daily, "Loans", await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetLoansPerDayAsync(30)), AppTheme.Violet, ViewType.Line);
        ChartHelper.Bars(_books, "Loans", await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetTopBooksAsync(8)), AppTheme.Blue);
        ChartHelper.Doughnut(_cats, "Categories", await AppHost.RunAsync(sp => sp.GetRequiredService<DashboardService>().GetTopCategoriesAsync(8)));
    }
}
