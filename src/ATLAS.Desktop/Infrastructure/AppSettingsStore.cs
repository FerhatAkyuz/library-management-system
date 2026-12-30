using System.Text.Json;

namespace ATLAS.Desktop.Infrastructure;

/// <summary>Per-user UI preferences (theme) stored under %AppData%\ATLAS. Contains no secrets.</summary>
public static class AppSettingsStore
{
    private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ATLAS");
    private static string FilePath => Path.Combine(Dir, "ui.json");

    public static bool LoadDark()
    {
        try { return File.Exists(FilePath) && JsonSerializer.Deserialize<UiPrefs>(File.ReadAllText(FilePath))?.Dark == true; }
        catch { return false; }
    }

    public static void SaveDark(bool dark)
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(new UiPrefs(dark))); }
        catch { /* preference is optional */ }
    }

    private sealed record UiPrefs(bool Dark);
}
