using ATLAS.Application.Intelligence;
using ATLAS.Desktop.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Dialogs;

public sealed class SimilarBooksDialog : XtraForm
{
    private readonly int _bookId;
    private readonly GridControl _grid; private readonly GridView _view;

    public SimilarBooksDialog(int bookId, string title)
    {
        _bookId = bookId; Text = $"Readers of '{title}' may also like"; Width = 980; Height = 480; StartPosition = FormStartPosition.CenterParent;
        (_grid, _view) = Ui.CreateGrid();
        Controls.Add(_grid);
        Shown += (_, _) => Ui.Safe(this, LoadAsync);
    }

    private async Task LoadAsync()
    {
        var recs = await AppHost.RunAsync(sp => sp.GetRequiredService<RecommendationService>().SimilarToBookAsync(_bookId, 10));
        _grid.DataSource = recs;
        Ui.HideColumns(_view, "BookId");
        Ui.Caption(_view, "Score", "Match %"); Ui.Caption(_view, "AvailableCopies", "Available");
        _view.BestFitColumns();
    }
}
