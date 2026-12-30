namespace ATLAS.Desktop.Infrastructure;

public interface IAppView
{
    string Title { get; }
    Task RefreshAsync();
    void FocusSearch();
}
