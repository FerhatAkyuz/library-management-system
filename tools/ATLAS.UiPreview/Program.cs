// Developer tool (not shipped): renders ATLAS screens against an in-memory database with demo data
// and prints PNG screenshots as base64 so they can be inspected from CI logs.
using ATLAS.Application.Abstractions;
using ATLAS.Desktop;
using ATLAS.Desktop.Forms;
using ATLAS.Desktop.Infrastructure;
using ATLAS.Desktop.Theme;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Security;
using ATLAS.Infrastructure.Seeding;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using System.Drawing.Imaging;

internal static class Preview
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        WindowsFormsSettings.EnableFormSkins();
        var screens = args.Length > 0 ? args : new[] { "login", "dashboard", "books", "loans", "analytics" };

        var services = new ServiceCollection();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddDbContext<AtlasDbContext>(o => o.UseInMemoryDatabase("preview").ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddScoped<IAtlasDbContext>(sp => sp.GetRequiredService<AtlasDbContext>());
        services.AddAtlasServices();
        AppHost.Services = services.BuildServiceProvider();

        using (var scope = AppHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AtlasDbContext>();
            foreach (var r in RoleNames.All) db.Roles.Add(new Role { Name = r });
            db.SaveChanges();
            var admin = new User { Username = "admin", DisplayName = "Demo Administrator", Email = "admin@example.com", PasswordHash = "x" };
            admin.UserRoles.Add(new UserRole { Role = db.Roles.Local.First(r => r.Name == RoleNames.Administrator) });
            db.Users.Add(admin); db.SaveChanges();
            DemoDataSeeder.SeedAsync(db, DateTime.UtcNow).GetAwaiter().GetResult();
        }
        AppHost.Session.SignIn(1, "admin", "Demo Administrator", [RoleNames.Administrator]);

        foreach (var dark in new[] { false, true })
        {
            AppTheme.Apply(dark);
            foreach (var screen in screens)
            {
                if (dark && screen != "dashboard" && screen != "books") continue;
                Form form = screen == "login" ? new LoginForm() : new MainForm();
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(0, 0);
                if (screen != "login") form.Size = new Size(1500, 900);
                form.Show();
                Pump(600);
                if (form is MainForm main && screen != "dashboard") main.Navigate(screen);
                Pump(3500);
                Emit(form, $"{(dark ? "dark-" : "")}{screen}");
                form.Hide(); form.Dispose();
            }
        }
    }

    private static void Pump(int ms)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < end) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(20); }
    }

    private static void Emit(Form form, string name)
    {
        using var bmp = new Bitmap(form.Width, form.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(form.Location, Point.Empty, form.Size);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        var b64 = Convert.ToBase64String(ms.ToArray());
        Console.WriteLine($"SHOT-BEGIN {name}");
        for (var i = 0; i < b64.Length; i += 300) Console.WriteLine("B64 " + b64.Substring(i, Math.Min(300, b64.Length - i)));
        Console.WriteLine("SHOT-END");
    }
}
