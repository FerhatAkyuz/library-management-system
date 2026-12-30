using ATLAS.Application.Common;
using ATLAS.Desktop.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace ATLAS.Desktop.Infrastructure;

public static class Ui
{
    public static void Error(IWin32Window? owner, string message) =>
        XtraMessageBox.Show(owner, message, "ATLAS", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void Info(IWin32Window? owner, string message) =>
        XtraMessageBox.Show(owner, message, "ATLAS", MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(IWin32Window? owner, string message) =>
        XtraMessageBox.Show(owner, message, "ATLAS", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>Shows the failure text of a <see cref="Result"/>; returns true when it succeeded.</summary>
    public static bool Check(IWin32Window? owner, Result r)
    {
        if (!r.Success) Error(owner, r.Error ?? "The operation failed.");
        return r.Success;
    }

    public static bool Check<T>(IWin32Window? owner, Result<T> r)
    {
        if (!r.Success) Error(owner, r.Error ?? "The operation failed.");
        return r.Success;
    }

    /// <summary>Runs an async UI action; unexpected exceptions become a friendly message instead of crashing.</summary>
    public static async void Safe(IWin32Window? owner, Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { Error(owner, "Something went wrong: " + ex.Message); }
    }

    public static (GridControl Grid, GridView View) CreateGrid()
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsBehavior.Editable = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.RowHeight = 30;
        view.CustomDrawEmptyForeground += (_, e) =>
        {
            var text = "No records to display.";
            using var font = AppTheme.Font(11);
            using var brush = new SolidBrush(AppTheme.TextMuted);
            var size = e.Graphics.MeasureString(text, font);
            e.Graphics.DrawString(text, font, brush, e.Bounds.X + (e.Bounds.Width - size.Width) / 2, e.Bounds.Y + 40);
        };
        view.ColumnPanelRowHeight = 34;
        return (grid, view);
    }

    public static void HideColumns(GridView view, params string[] fields)
    {
        foreach (var f in fields)
            if (view.Columns.ColumnByFieldName(f) is { } c) c.Visible = false;
    }

    public static void Caption(GridView view, string field, string caption)
    {
        if (view.Columns.ColumnByFieldName(field) is { } c) c.Caption = caption;
    }

    public static void FormatDate(GridView view, string field, string format = "yyyy-MM-dd")
    {
        if (view.Columns.ColumnByFieldName(field) is not { } c) return;
        c.DisplayFormat.FormatType = FormatType.DateTime;
        c.DisplayFormat.FormatString = format;
    }

    public static void FormatMoney(GridView view, string field)
    {
        if (view.Columns.ColumnByFieldName(field) is not { } c) return;
        c.DisplayFormat.FormatType = FormatType.Numeric;
        c.DisplayFormat.FormatString = "N2";
    }

    public static SimpleButton Button(string text, Action onClick, bool primary = false)
    {
        var b = new SimpleButton { Text = text, Height = 34 };
        b.Width = Math.Max(100, TextRenderer.MeasureText(text, AppTheme.Font(10f, FontStyle.Bold)).Width + 40);
        if (primary) { b.Appearance.BackColor = AppTheme.Blue; b.Appearance.ForeColor = Color.White; b.Appearance.Options.UseBackColor = true; b.Appearance.Options.UseForeColor = true; b.Appearance.Font = AppTheme.Font(9.5f, FontStyle.Bold); b.Appearance.Options.UseFont = true; }
        b.Click += (_, _) => onClick();
        return b;
    }

    public static LabelControl Title(string text) =>
        new() { Text = text, Appearance = { Font = AppTheme.Font(18, FontStyle.Bold), Options = { UseFont = true } }, AutoSizeMode = LabelAutoSizeMode.None, Height = 38, Dock = DockStyle.Top };
}
