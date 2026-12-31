using ATLAS.Application.Auth;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using ATLAS.Desktop.Views;
using ATLAS.Domain.Enums;
using DevExpress.Utils;
using DevExpress.XtraBars.FluentDesignSystem;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace ATLAS.Desktop.Forms;

public sealed class MainForm : FluentDesignForm
{
    private readonly AccordionControl _nav = new() { Dock = DockStyle.Left, Width = 260 };
    private readonly FluentDesignFormContainer _container = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, Func<IAppView>> _screens = new();
    private IAppView? _current;
    private string? _currentKey;
    private readonly Dictionary<string, AccordionControlElement> _items = new();

    public MainForm()
    {
        Text = "ATLAS - Advanced Library Management System";
        Width = 1400; Height = 860;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        ControlContainer = _container;
        NavigationControl = _nav;
        Controls.Add(_container);
        Controls.Add(_nav);

        _nav.OptionsMinimizing.AllowMinimizeMode = DefaultBoolean.True;
        _nav.ViewType = AccordionControlViewType.HamburgerMenu;
        _nav.AllowItemSelection = true;
        _nav.ScrollBarMode = ScrollBarMode.Hidden;

        BuildNavigation();
        FormClosing += OnClosing;
    }

    private void BuildNavigation()
    {
        var session = AppHost.Session;
        var main = Group("Library");
        Add(main, "dashboard", "Dashboard", () => new DashboardView());
        Add(main, "books", "Books", () => new BooksView());
        Add(main, "members", "Members", () => new MembersView());

        var circ = Group("Circulation");
        Add(circ, "loans", "Loans and returns", () => new LoansView());
        Add(circ, "reservations", "Reservations", () => new ReservationsView());
        Add(circ, "fines", "Fines", () => new FinesView());

        var insight = Group("Insight");
        Add(insight, "assistant", "AI Assistant", () => new AssistantView());
        Add(insight, "reports", "Reports", () => new ReportsView());
        Add(insight, "analytics", "Analytics", () => new AnalyticsView());
        Add(insight, "notifications", "Notifications", () => new NotificationsView());

        if (session.IsInRole(RoleNames.Administrator) || session.IsInRole(RoleNames.Librarian))
        {
            var admin = Group("Administration");
            Add(admin, "audit", "Audit log", () => new AuditView());
            Add(admin, "settings", "Settings", () => new SettingsView());
        }

        var account = Group($"{session.DisplayName} ({string.Join(", ", session.Roles)})");
        var theme = new AccordionControlElement(ElementStyle.Item) { Text = "Toggle light / dark" };
        theme.Click += (_, _) => { AppSettingsStore.SaveDark(!AppTheme.IsDark); AppTheme.Apply(!AppTheme.IsDark); };
        account.Elements.Add(theme);
        var pw = new AccordionControlElement(ElementStyle.Item) { Text = "Change password" };
        pw.Click += (_, _) => new Dialogs.ChangePasswordDialog().ShowDialog(this);
        account.Elements.Add(pw);
        var logout = new AccordionControlElement(ElementStyle.Item) { Text = "Sign out" };
        logout.Click += async (_, _) => { await AppHost.RunAsync(sp => sp.GetRequiredService<AuthService>().LogoutAsync()); DialogResult = DialogResult.Retry; Close(); };
        account.Elements.Add(logout);

        Shown += (_, _) =>
        {
            Navigate("dashboard");
            Ui.Safe(this, OfferDemoDataIfEmptyAsync);
        };
    }

    private async Task OfferDemoDataIfEmptyAsync()
    {
        if (!AppHost.Session.IsInRole(RoleNames.Administrator)) return;
        var empty = await AppHost.RunAsync(async sp => !(await sp.GetRequiredService<ATLAS.Application.Catalog.CatalogService>().SearchAsync(null, true)).Any());
        if (!empty) return;
        if (await DemoData.OfferAsync(this, "The library is empty. Load demo data (books, members, loans) for a quick tour?"))
        {
            _currentKey = null;
            Navigate("dashboard");
        }
    }

    private AccordionControlElement Group(string text)
    {
        var g = new AccordionControlElement(ElementStyle.Group) { Text = text, Expanded = true };
        _nav.Elements.Add(g);
        return g;
    }

    private void Add(AccordionControlElement group, string key, string text, Func<IAppView> factory)
    {
        _screens[key] = factory;
        var item = new AccordionControlElement(ElementStyle.Item) { Text = text };
        item.Click += (_, _) => Navigate(key);
        group.Elements.Add(item);
        _items[key] = item;
    }

    public void Navigate(string key)
    {
        if (_currentKey == key) return;
        _currentKey = key;
        if (_current is Control old) { _container.Controls.Remove(old); old.Dispose(); }
        var view = _screens[key]();
        _current = view;
        var control = (Control)view;
        control.Dock = DockStyle.Fill;
        _container.Controls.Add(control);
        Ui.Safe(this, view.RefreshAsync);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F5: if (_current is not null) Ui.Safe(this, _current.RefreshAsync); return true;
            case Keys.Control | Keys.F: _current?.FocusSearch(); return true;
            case Keys.Control | Keys.D1: Navigate("dashboard"); return true;
            case Keys.Control | Keys.D2: Navigate("books"); return true;
            case Keys.Control | Keys.D3: Navigate("members"); return true;
            case Keys.Control | Keys.D4: Navigate("loans"); return true;
            case Keys.Control | Keys.D5: Navigate("assistant"); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.Retry) return; // sign-out
        if (!Ui.Confirm(this, "Exit ATLAS?")) e.Cancel = true;
    }
}
