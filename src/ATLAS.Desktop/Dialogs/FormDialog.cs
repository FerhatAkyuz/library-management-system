using ATLAS.Desktop.Theme;
using DevExpress.XtraEditors;

namespace ATLAS.Desktop.Dialogs;

/// <summary>Small modal form: label/editor rows plus Save and Cancel. Override <see cref="SaveAsync"/>.</summary>
public abstract class FormDialog : XtraForm
{
    private readonly TableLayoutPanel _table = new() { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Padding = new Padding(20, 20, 20, 8) };
    private readonly SimpleButton _ok = new() { Text = "Save", Width = 100, Height = 34 };

    protected FormDialog(string title, int width = 480)
    {
        Text = title;
        Width = width;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var cancel = new SimpleButton { Text = "Cancel", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };
        _ok.Appearance.BackColor = AppTheme.Blue; _ok.Appearance.ForeColor = Color.White;
        _ok.Appearance.Options.UseBackColor = true; _ok.Appearance.Options.UseForeColor = true;
        _ok.Click += async (_, _) =>
        {
            _ok.Enabled = false;
            try { if (await SaveAsync()) { DialogResult = DialogResult.OK; Close(); } }
            catch (Exception ex) { Infrastructure.Ui.Error(this, "Something went wrong: " + ex.Message); }
            finally { _ok.Enabled = true; }
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 56, Padding = new Padding(16, 10, 16, 10) };
        buttons.Controls.Add(cancel); buttons.Controls.Add(_ok);
        Controls.Add(_table); Controls.Add(buttons);
        CancelButton = cancel;
    }

    protected T AddRow<T>(string label, T editor, int height = 30) where T : Control
    {
        var row = _table.RowCount++;
        _table.RowStyles.Add(new RowStyle(SizeType.Absolute, height + 12));
        _table.Controls.Add(new LabelControl { Text = label, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 6, 0, 0) }, 0, row);
        editor.Dock = DockStyle.Fill; editor.Margin = new Padding(0, 0, 0, 8);
        _table.Controls.Add(editor, 1, row);
        ClientSize = new Size(Width, 20 + _table.RowStyles.Cast<RowStyle>().Sum(r => (int)r.Height) + 56 + 12);
        return editor;
    }

    protected abstract Task<bool> SaveAsync();
}
