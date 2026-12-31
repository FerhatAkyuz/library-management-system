using ATLAS.Application.Catalog;
using ATLAS.Desktop.Dialogs;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using ATLAS.Domain.Enums;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Views;

public sealed class BooksView : BaseView
{
    private readonly GridControl _grid; private readonly GridView _view;
    private readonly CheckEdit _archived = new() { Text = "Show archived", Margin = new Padding(8, 8, 0, 0), Width = 130 };

    public override string Title => "Books";

    public BooksView()
    {
        (_grid, _view) = Ui.CreateGrid();
        AddSearch(_grid);
        AddButton("Add book", Add, primary: true);
        AddButton("Edit", Edit);
        AddButton("Copies", Copies);
        AddButton("Similar books (AI)", Similar);
        AddButton("Archive / restore", ToggleArchive);
        Toolbar.Controls.Add(_archived);
        _archived.CheckedChanged += (_, _) => Ui.Safe(this, RefreshAsync);
        _view.DoubleClick += (_, _) => Edit();
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && _view.GetRow(e.RowHandle) is BookListItem b && b.IsArchived) { e.Appearance.ForeColor = AppTheme.TextMuted; }
            else if (e.RowHandle >= 0 && _view.GetRow(e.RowHandle) is BookListItem c && c.TotalCopies > 0 && c.AvailableCopies == 0) { e.Appearance.ForeColor = AppTheme.Warning; }
        };
        Compose(_grid);
    }

    private BookListItem? Selected => _view.GetFocusedRow() as BookListItem;

    public override async Task RefreshAsync()
    {
        var rows = await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().SearchAsync(null, _archived.Checked));
        _grid.DataSource = rows;
        Ui.HideColumns(_view, "Id", "IsArchived");
        Ui.Caption(_view, "Isbn", "ISBN"); Ui.Caption(_view, "PublicationYear", "Year");
        Ui.Caption(_view, "TotalCopies", "Copies"); Ui.Caption(_view, "AvailableCopies", "Available");
        _view.BestFitColumns();
    }

    private void Add() { if (new BookEditDialog().ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync); }

    private void Edit()
    {
        if (Selected is not { } b) { Ui.Info(this, "Select a row first."); return; }
        if (new BookEditDialog(b).ShowDialog(this) == DialogResult.OK) Ui.Safe(this, RefreshAsync);
    }

    private void Copies()
    {
        if (Selected is not { } b) { Ui.Info(this, "Select a row first."); return; }
        using var dlg = new CopiesDialog(b.Id, b.Title);
        dlg.ShowDialog(this);
        Ui.Safe(this, RefreshAsync);
    }

    private void Similar()
    {
        if (Selected is not { } b) { Ui.Info(this, "Select a row first."); return; }
        using var dlg = new SimilarBooksDialog(b.Id, b.Title);
        dlg.ShowDialog(this);
    }

    private void ToggleArchive() => Ui.Safe(this, async () =>
    {
        if (Selected is not { } b) { Ui.Info(this, "Select a row first."); return; }
        var r = await AppHost.RunAsync(sp => b.IsArchived ? sp.GetRequiredService<CatalogService>().RestoreBookAsync(b.Id) : sp.GetRequiredService<CatalogService>().ArchiveBookAsync(b.Id));
        if (Ui.Check(this, r)) await RefreshAsync();
    });
}

/// <summary>Lists the physical copies of a title and lets staff add copies or mark them lost/damaged/available.</summary>
public sealed class CopiesDialog : XtraForm
{
    private readonly int _bookId;
    private readonly GridControl _grid; private readonly GridView _view;

    public CopiesDialog(int bookId, string title)
    {
        _bookId = bookId; Text = $"Copies - {title}"; Width = 720; Height = 460; StartPosition = FormStartPosition.CenterParent;
        (_grid, _view) = Ui.CreateGrid();
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(12, 8, 0, 0) };
        bar.Controls.Add(Ui.Button("Add copies", () => { if (new AddCopiesDialog(_bookId).ShowDialog(this) == DialogResult.OK) Ui.Safe(this, LoadAsync); }, true));
        bar.Controls.Add(Ui.Button("Mark available", () => SetStatus(CopyStatus.Available)));
        bar.Controls.Add(Ui.Button("Mark lost", () => SetStatus(CopyStatus.Lost)));
        bar.Controls.Add(Ui.Button("Mark damaged", () => SetStatus(CopyStatus.Damaged)));
        foreach (Control c in bar.Controls) c.Margin = new Padding(0, 0, 8, 0);
        Controls.Add(_grid); Controls.Add(bar);
        Shown += (_, _) => Ui.Safe(this, LoadAsync);
    }

    private async Task LoadAsync()
    {
        _grid.DataSource = await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().GetCopiesAsync(_bookId));
        Ui.HideColumns(_view, "Id");
    }

    private void SetStatus(CopyStatus status) => Ui.Safe(this, async () =>
    {
        if (_view.GetFocusedRow() is not CopyItem c) return;
        var r = await AppHost.RunAsync(sp => sp.GetRequiredService<CatalogService>().SetCopyStatusAsync(c.Id, status));
        if (Ui.Check(this, r)) await LoadAsync();
    });
}
