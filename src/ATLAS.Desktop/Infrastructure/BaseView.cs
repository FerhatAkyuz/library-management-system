using DevExpress.XtraEditors;

namespace ATLAS.Desktop.Infrastructure;

/// <summary>Base for module screens: title bar + toolbar + content, refresh and search focus.</summary>
public abstract class BaseView : XtraUserControl, IAppView
{
    protected readonly FlowLayoutPanel Toolbar = new() { Dock = DockStyle.Top, Height = 48, Padding = new Padding(0, 6, 0, 6), WrapContents = false };
    protected SearchControl? Search;

    public abstract string Title { get; }
    public abstract Task RefreshAsync();

    protected BaseView() { Dock = DockStyle.Fill; Padding = new Padding(20, 16, 20, 16); }

    protected void Compose(Control content)
    {
        // Controls are added bottom-up because of Dock ordering.
        Controls.Add(content);
        Controls.Add(Toolbar);
        Controls.Add(Ui.Title(Title));
    }

    protected SearchControl AddSearch(DevExpress.XtraGrid.GridControl grid)
    {
        Search = new SearchControl { Client = grid, Width = 280, Margin = new Padding(0, 4, 12, 0) };
        Search.Properties.NullValuePrompt = "Search... (Ctrl+F)";
        Toolbar.Controls.Add(Search);
        return Search;
    }

    public void FocusSearch() => Search?.Focus();

    protected void AddButton(string text, Action onClick, bool primary = false)
    {
        var b = Ui.Button(text, onClick, primary);
        b.Margin = new Padding(0, 0, 8, 0);
        Toolbar.Controls.Add(b);
    }
}
