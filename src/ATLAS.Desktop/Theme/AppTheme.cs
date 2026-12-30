using DevExpress.LookAndFeel;

namespace ATLAS.Desktop.Theme;

/// <summary>ATLAS design tokens (see docs/design-system.md). All colours/spacing come from here.</summary>
public static class AppTheme
{
    public static readonly Color Navy = ColorTranslator.FromHtml("#0B1F3A");
    public static readonly Color Blue = ColorTranslator.FromHtml("#2F6BFF");
    public static readonly Color Violet = ColorTranslator.FromHtml("#7C6BF2");
    public static readonly Color Success = ColorTranslator.FromHtml("#16A34A");
    public static readonly Color Warning = ColorTranslator.FromHtml("#F59E0B");
    public static readonly Color Danger = ColorTranslator.FromHtml("#DC2626");
    public static readonly Color LightBackground = ColorTranslator.FromHtml("#F4F6FA");
    public static readonly Color DarkBackground = ColorTranslator.FromHtml("#0F1624");
    public static readonly Color DarkSurface = ColorTranslator.FromHtml("#172033");

    public const int Gap = 12;
    public const string FontFamily = "Segoe UI";

    public static bool IsDark { get; private set; }
    public static Color PageBackground => IsDark ? DarkBackground : LightBackground;
    public static Color Surface => IsDark ? DarkSurface : Color.White;
    public static Color TextPrimary => IsDark ? Color.FromArgb(235, 239, 247) : ColorTranslator.FromHtml("#101828");
    public static Color TextMuted => IsDark ? Color.FromArgb(160, 172, 194) : ColorTranslator.FromHtml("#667085");

    public static event Action? Changed;

    public static void Apply(bool dark)
    {
        IsDark = dark;
        if (dark) UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI, "Darkness");
        else UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);
        Changed?.Invoke();
    }

    public static Font Font(float size, FontStyle style = FontStyle.Regular) => new(FontFamily, size, style);
}
