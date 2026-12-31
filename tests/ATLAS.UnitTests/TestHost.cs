using ATLAS.Application.Abstractions;
using ATLAS.Application.Auth;
using ATLAS.Application.Catalog;
using ATLAS.Application.Common;
using ATLAS.Application.Dashboard;
using ATLAS.Application.Fines;
using ATLAS.Application.Intelligence;
using ATLAS.Application.Loans;
using ATLAS.Application.Members;
using ATLAS.Application.Reservations;
using ATLAS.Application.Settings;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ATLAS.UnitTests;

public sealed class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);
    public void Advance(TimeSpan by) => UtcNow += by;
}

/// <summary>Wires the real services onto an in-memory database. Unique/filtered indexes are NOT enforced here; see integration tests.</summary>
public sealed class TestHost : IDisposable
{
    public FakeClock Clock { get; } = new();
    public AtlasDbContext Db { get; }
    public SessionContext Session { get; } = new();
    public AuditWriter Audit { get; }
    public SettingsService Settings { get; }
    public AuthService Auth { get; }
    public LoanService Loans { get; }
    public CatalogService Catalog { get; }
    public MemberService Members { get; }
    public ReservationService Reservations { get; }
    public FineService Fines { get; }
    public RecommendationService Recommender { get; }
    public RiskService Risk { get; }
    public AssistantService Assistant { get; }
    public User Librarian { get; private set; } = null!;

    public TestHost()
    {
        var options = new DbContextOptionsBuilder<AtlasDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        Db = new AtlasDbContext(options, Clock);
        Audit = new AuditWriter(Db, Session, Clock);
        Settings = new SettingsService(Db, Clock);
        Auth = new AuthService(Db, new BCryptPasswordHasher(), Clock, Session, Audit);
        Loans = new LoanService(Db, Clock, Session, Settings, Audit);
        Catalog = new CatalogService(Db, Audit);
        Members = new MemberService(Db, Clock, Audit);
        Reservations = new ReservationService(Db, Clock, Settings, Audit);
        Fines = new FineService(Db, Clock, Session, Audit);
        Recommender = new RecommendationService(Db);
        Risk = new RiskService(Db, Clock);
        Assistant = new AssistantService(Db, Clock, Recommender, Risk, new DashboardService(Db, Clock));
        Seed();
    }

    private void Seed()
    {
        foreach (var r in RoleNames.All) Db.Roles.Add(new Role { Name = r });
        Db.SaveChanges();
        Librarian = new User { Username = "lib", DisplayName = "Lib", Email = "lib@example.com", PasswordHash = "x" };
        Librarian.UserRoles.Add(new UserRole { Role = Db.Roles.Local.First(r => r.Name == RoleNames.Librarian) });
        Db.Users.Add(Librarian);
        Db.SaveChanges();
        Session.SignIn(Librarian.Id, Librarian.Username, Librarian.DisplayName, [RoleNames.Librarian]);
    }

    public async Task<Member> AddMemberAsync(string name = "Test Member", MemberStatus status = MemberStatus.Active)
    {
        var m = new Member { MemberNumber = $"M{Db.Members.Count() + 1:D5}", FullName = name, Status = status, RegisteredAtUtc = Clock.UtcNow };
        Db.Members.Add(m); await Db.SaveChangesAsync(); return m;
    }

    public async Task<(Book Book, List<BookCopy> Copies)> AddBookAsync(string title = "Book", int copies = 1)
    {
        var b = new Book { Title = title, Isbn = "" };
        for (var i = 0; i < copies; i++) b.Copies.Add(new BookCopy { Barcode = $"{title}-{i + 1}", Status = CopyStatus.Available });
        Db.Books.Add(b); await Db.SaveChangesAsync();
        return (b, b.Copies.ToList());
    }

    public void Dispose() => Db.Dispose();
}
