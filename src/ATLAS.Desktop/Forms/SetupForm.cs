using ATLAS.Application.Auth;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Forms;

/// <summary>First run: creates the initial administrator. No default password ever exists.</summary>
public sealed class SetupForm : XtraForm
{
    private readonly TextEdit _user = new(), _name = new(), _email = new(), _pass = new(), _pass2 = new();
    private readonly SimpleButton _create = new() { Text = "Create administrator", Height = 40 };
    private readonly LabelControl _message = new() { AutoSizeMode = LabelAutoSizeMode.None, Height = 40 };

    public SetupForm()
    {
        Text = "ATLAS - First-time setup";
        ClientSize = new Size(760, 560);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;

        _user.Properties.NullValuePrompt = "Username (min 3 characters)";
        _name.Properties.NullValuePrompt = "Full name";
        _email.Properties.NullValuePrompt = "Email";
        _pass.Properties.NullValuePrompt = "Password (min 8, letters and digits)";
        _pass2.Properties.NullValuePrompt = "Repeat password";
        _pass.Properties.UseSystemPasswordChar = _pass2.Properties.UseSystemPasswordChar = true;
        _create.Appearance.BackColor = AppTheme.Blue; _create.Appearance.ForeColor = Color.White;
        _create.Appearance.Options.UseBackColor = _create.Appearance.Options.UseForeColor = true;
        _message.Appearance.ForeColor = AppTheme.Danger; _message.Appearance.Options.UseForeColor = true;

        var heading = new LabelControl { Text = "Set up ATLAS", AutoSizeMode = LabelAutoSizeMode.None, Height = 40 };
        heading.Appearance.Font = AppTheme.Font(20, FontStyle.Bold); heading.Appearance.Options.UseFont = true;
        var sub = new LabelControl { Text = "Create the first administrator account.", AutoSizeMode = LabelAutoSizeMode.None, Height = 28 };

        var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(48, 36, 48, 20) };
        foreach (Control c in new Control[] { heading, sub, _user, _name, _email, _pass, _pass2, _create, _message })
        {
            c.Width = 360; c.Margin = new Padding(0, 0, 0, 12); stack.Controls.Add(c);
        }
        Controls.Add(stack); Controls.Add(new BrandPanel());
        _create.Click += async (_, _) => await CreateAsync();
    }

    private async Task CreateAsync()
    {
        _message.Text = "";
        if (_pass.Text != _pass2.Text) { _message.Text = "Passwords do not match."; return; }
        _create.Enabled = false;
        try
        {
            var r = await AppHost.RunAsync(sp => sp.GetRequiredService<AuthService>()
                .CreateInitialAdministratorAsync(_user.Text, _name.Text, _email.Text, _pass.Text));
            if (r.Success) { DialogResult = DialogResult.OK; Close(); } else _message.Text = r.Error;
        }
        catch (Exception ex) { _message.Text = ex.Message; }
        finally { _create.Enabled = true; }
    }
}
