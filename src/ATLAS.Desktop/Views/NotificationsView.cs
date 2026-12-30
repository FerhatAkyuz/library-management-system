using ATLAS.Application.Notifications;
using ATLAS.Desktop.Infrastructure;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class NotificationsView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    public override string Title => "Notifications";

    public NotificationsView()
    {
        (_grid, _view) = Ui.CreateGrid();
        AddSearch(_grid);
        AddButton("Check overdue loans", () => Ui.Safe(this, async () =>
        {
            var n = await AppHost.RunAsync(sp => sp.GetRequiredService<NotificationService>().RefreshOverdueAlertsAsync());
            Ui.Info(this, n == 0 ? "No new overdue alerts." : $"{n} new overdue alert(s) created.");
            await RefreshAsync();
        }), true);
        AddButton("Mark all read", () => Ui.Safe(this, async () =>
        {
            await AppHost.RunAsync(sp => sp.GetRequiredService<NotificationService>().MarkAllReadAsync());
            await RefreshAsync();
        }));
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && _view.GetRow(e.RowHandle) is NotificationItem n && !n.IsRead) e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
        };
        Compose(_grid);
    }

    public override async Task RefreshAsync()
    {
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<NotificationService>().ListAsync());
        Ui.HideColumns(_view, "Id");
        Ui.Caption(_view, "CreatedAtUtc", "When"); Ui.FormatDate(_view, "CreatedAtUtc", "yyyy-MM-dd HH:mm");
        _view.BestFitColumns();
    }
}
