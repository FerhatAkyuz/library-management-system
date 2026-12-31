using ATLAS.Application.Catalog;
using ATLAS.Application.Members;
using ATLAS.Application.Reservations;
using ATLAS.Desktop.Dialogs;
using ATLAS.Desktop.Infrastructure;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class ReservationsView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    public override string Title => "Reservations";

    public ReservationsView()
    {
        (_grid, _view) = Ui.CreateGrid();
        AddSearch(_grid);
        AddButton("New reservation", NewReservation, primary: true);
        AddButton("Cancel", Cancel);
        AddButton("Expire stale", Expire);
        Compose(_grid);
    }

    public override async Task RefreshAsync()
    {
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<ReservationService>().ListAsync(openOnly: true));
        Ui.HideColumns(_view, "Id");
        Ui.Caption(_view, "MemberNumber", "Member no"); Ui.Caption(_view, "MemberName", "Member");
        Ui.Caption(_view, "ReservedAtUtc", "Reserved"); Ui.Caption(_view, "ExpiresAtUtc", "Pickup until"); Ui.Caption(_view, "QueuePosition", "Queue");
        Ui.FormatDate(_view, "ReservedAtUtc"); Ui.FormatDate(_view, "ExpiresAtUtc");
        _view.BestFitColumns();
    }

    private void NewReservation() => Ui.Safe(this, async () =>
    {
        var books = (await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().SearchAsync(null))).Where(b => b.AvailableCopies == 0 && b.TotalCopies > 0).ToList();
        var members = (await AppHost.RunAsync(sp => sp.GetRequiredService<MemberService>().SearchAsync(null))).Where(m => m.Status == "Active").ToList();
        if (books.Count == 0) { Ui.Info(this, "Every title has a copy available right now, so nothing needs to be reserved."); return; }
        if (new NewReservationDialog(books, members).ShowDialog(this) == DialogResult.OK) await RefreshAsync();
    });

    private void Cancel() => Ui.Safe(this, async () =>
    {
        if (_view.GetFocusedRow() is not ReservationListItem r) { Ui.Info(this, "Select a row first."); return; }
        if (!Ui.Confirm(this, $"Cancel the reservation of '{r.Title}' for {r.MemberName}?")) return;
        if (Ui.Check(this, await AppHost.RunAsync(sp => sp.GetRequiredService<ReservationService>().CancelAsync(r.Id)))) await RefreshAsync();
    });

    private void Expire() => Ui.Safe(this, async () =>
    {
        var n = await AppHost.RunAsync(sp => sp.GetRequiredService<ReservationService>().ExpireOverdueAsync());
        Ui.Info(this, n == 0 ? "No reservations have passed their pickup window." : $"{n} reservation(s) expired.");
        await RefreshAsync();
    });
}
