using ATLAS.Desktop.Theme;

namespace ATLAS.Desktop.Forms;

/// <summary>Navy brand panel used on the sign-in and setup screens.</summary>
public sealed class BrandPanel : Panel
{
    public BrandPanel()
    {
        Dock = DockStyle.Left; Width = 300; BackColor = AppTheme.Navy;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var accent = new SolidBrush(Color.FromArgb(60, AppTheme.Violet)))
            e.Graphics.FillEllipse(accent, -80, Height - 240, 360, 360);
        using (var accent2 = new SolidBrush(Color.FromArgb(70, AppTheme.Blue)))
            e.Graphics.FillEllipse(accent2, Width - 160, -90, 260, 260);
        using var logo = new Font(AppTheme.FontFamily, 34, FontStyle.Bold);
        using var sub = new Font(AppTheme.FontFamily, 10.5f);
        using var white = new SolidBrush(Color.White);
        using var soft = new SolidBrush(Color.FromArgb(190, 205, 235));
        e.Graphics.DrawString("ATLAS", logo, white, 32, 110);
        e.Graphics.DrawString("Advanced Library\nManagement System", sub, soft, 36, 178);
    }
}
