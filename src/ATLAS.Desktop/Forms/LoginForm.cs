using ATLAS.Application.Auth;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Forms;

public sealed class LoginForm : XtraForm
{
    private readonly TextEdit _user = new();
    private readonly TextEdit _pass = new();
    private readonly SimpleButton _signIn = new() { Text = "Sign in", Height = 40 };
    private readonly LabelControl _message = new() { AutoSizeMode = LabelAutoSizeMode.None, Height = 40 };

    public LoginForm()
    {
        Text = "ATLAS - Sign in";
        ClientSize = new Size(760, 440);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;

        _user.Properties.NullValuePrompt = "Username";
        _pass.Properties.NullValuePrompt = "Password";
        _pass.Properties.UseSystemPasswordChar = true;
        _user.Font = _pass.Font = AppTheme.Font(11);
        _signIn.Appearance.BackColor = AppTheme.Blue; _signIn.Appearance.ForeColor = Color.White;
        _signIn.Appearance.Font = AppTheme.Font(11, FontStyle.Bold);
        _signIn.Appearance.Options.UseBackColor = _signIn.Appearance.Options.UseForeColor = _signIn.Appearance.Options.UseFont = true;
        _message.Appearance.ForeColor = AppTheme.Danger; _message.Appearance.Options.UseForeColor = true;

        var heading = new LabelControl { Text = "Welcome back", AutoSizeMode = LabelAutoSizeMode.None, Height = 40 };
        heading.Appearance.Font = AppTheme.Font(20, FontStyle.Bold); heading.Appearance.Options.UseFont = true;
        var sub = new LabelControl { Text = "Sign in to manage the library", AutoSizeMode = LabelAutoSizeMode.None, Height = 28 };

        var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(48, 60, 48, 20) };
        foreach (Control c in new Control[] { heading, sub, _user, _pass, _signIn, _message })
        {
            c.Width = 360; c.Margin = new Padding(0, 0, 0, 14); stack.Controls.Add(c);
        }
        _user.Height = _pass.Height = 36;
        Controls.Add(stack); Controls.Add(new BrandPanel());
        AcceptButton = new SimpleButton(); // Enter handled below
        _signIn.Click += async (_, _) => await SignInAsync();
        _pass.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SignInAsync(); } };
        _user.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _pass.Focus(); } };
        Shown += (_, _) => _user.Focus();
    }

    private async Task SignInAsync()
    {
        _signIn.Enabled = false; _message.Text = "";
        try
        {
            var result = await AppHost.RunAsync(sp => sp.GetRequiredService<AuthService>().LoginAsync(_user.Text, _pass.Text));
            if (result.Success) { DialogResult = DialogResult.OK; Close(); }
            else { _message.Text = result.Error; _pass.Text = ""; _pass.Focus(); }
        }
        catch (Exception ex) { _message.Text = "Could not sign in: " + ex.Message; }
        finally { _signIn.Enabled = true; }
    }
}
