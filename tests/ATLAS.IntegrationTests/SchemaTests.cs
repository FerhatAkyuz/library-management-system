using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ATLAS.IntegrationTests;

public class SchemaTests
{
    private static async Task<(User, Member, BookCopy)> BaseDataAsync(ATLAS.Infrastructure.Persistence.AtlasDbContext ctx)
    {
        var user = new User { Username = "u", DisplayName = "U", Email = "u@example.com", PasswordHash = "hash" };
        var member = new Member { MemberNumber = "M1", FullName = "Member", RegisteredAtUtc = DateTime.UtcNow };
        var book = new Book { Title = "T", Isbn = "" };
        var copy = new BookCopy { Barcode = "C1", Book = book };
        ctx.AddRange(user, member, book, copy);
        await ctx.SaveChangesAsync();
        return (user, member, copy);
    }

    [SqlServerFact]
    public async Task Migrations_Apply_AndRolesAreSeeded()
    {
        var (ctx, drop) = await Db.CreateAsync();
        try
        {
            Assert.Equal(3, await ctx.Roles.CountAsync());
            Assert.Empty(await ctx.Database.GetPendingMigrationsAsync());
        }
        finally { await drop(); }
    }

    [SqlServerFact]
    public async Task Database_RejectsSecondActiveLoanForSameCopy()
    {
        var (ctx, drop) = await Db.CreateAsync();
        try
        {
            var (user, member, copy) = await BaseDataAsync(ctx);
            var now = DateTime.UtcNow;
            ctx.Loans.Add(new Loan { BookCopyId = copy.Id, MemberId = member.Id, IssuedByUserId = user.Id, LoanedAtUtc = now, DueAtUtc = now.AddDays(14) });
            await ctx.SaveChangesAsync();
            ctx.Loans.Add(new Loan { BookCopyId = copy.Id, MemberId = member.Id, IssuedByUserId = user.Id, LoanedAtUtc = now, DueAtUtc = now.AddDays(14) });
            await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync());
        }
        finally { await drop(); }
    }

    [SqlServerFact]
    public async Task Database_AllowsNewLoan_AfterReturn()
    {
        var (ctx, drop) = await Db.CreateAsync();
        try
        {
            var (user, member, copy) = await BaseDataAsync(ctx);
            var now = DateTime.UtcNow;
            ctx.Loans.Add(new Loan { BookCopyId = copy.Id, MemberId = member.Id, IssuedByUserId = user.Id, LoanedAtUtc = now, DueAtUtc = now.AddDays(14), ReturnedAtUtc = now });
            ctx.Loans.Add(new Loan { BookCopyId = copy.Id, MemberId = member.Id, IssuedByUserId = user.Id, LoanedAtUtc = now, DueAtUtc = now.AddDays(14) });
            await ctx.SaveChangesAsync();
            Assert.Equal(2, await ctx.Loans.CountAsync());
        }
        finally { await drop(); }
    }

    [SqlServerFact]
    public async Task Database_RejectsDuplicateIsbn_ButAllowsManyBlankIsbns()
    {
        var (ctx, drop) = await Db.CreateAsync();
        try
        {
            ctx.Books.AddRange(new Book { Title = "A", Isbn = "" }, new Book { Title = "B", Isbn = "" });
            await ctx.SaveChangesAsync();
            ctx.Books.AddRange(new Book { Title = "C", Isbn = "9783161484100" }, new Book { Title = "D", Isbn = "9783161484100" });
            await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync());
        }
        finally { await drop(); }
    }

    [SqlServerFact]
    public async Task RowVersion_DetectsConcurrentUpdate()
    {
        var (ctx, drop) = await Db.CreateAsync();
        try
        {
            await BaseDataAsync(ctx);
            var other = new ATLAS.Infrastructure.Persistence.AtlasDbContext(
                new DbContextOptionsBuilder<ATLAS.Infrastructure.Persistence.AtlasDbContext>().UseSqlServer(ctx.Database.GetConnectionString()!).Options);
            var a = await ctx.Members.FirstAsync();
            var b = await other.Members.FirstAsync();
            a.FullName = "First writer"; await ctx.SaveChangesAsync();
            b.FullName = "Second writer";
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => other.SaveChangesAsync());
            await other.DisposeAsync();
        }
        finally { await drop(); }
    }

    [SqlServerFact]
    public async Task DemoSeeder_BuildsARichLibrary_AndCanBeResetAndReloaded()
    {
        var (ctx, drop) = await Db.CreateAsync();
        try
        {
            ctx.Users.Add(new User { Username = "admin", DisplayName = "A", Email = "a@example.com", PasswordHash = "h" });
            await ctx.SaveChangesAsync();
            var now = DateTime.UtcNow;
            Assert.True(await ATLAS.Infrastructure.Seeding.DemoDataSeeder.SeedAsync(ctx, now));
            Assert.False(await ATLAS.Infrastructure.Seeding.DemoDataSeeder.SeedAsync(ctx, now));

            Assert.True(await ctx.Books.CountAsync() >= 120);
            Assert.True(await ctx.BookCopies.CountAsync() >= 250);
            Assert.True(await ctx.Members.CountAsync() >= 150);
            Assert.True(await ctx.Loans.CountAsync(l => l.ReturnedAtUtc != null) >= 500);
            Assert.True(await ctx.Loans.CountAsync(l => l.ReturnedAtUtc == null) >= 40);
            Assert.True(await ctx.Loans.CountAsync(l => l.ReturnedAtUtc == null && l.DueAtUtc < now) >= 10);
            Assert.True(await ctx.Fines.AnyAsync(f => f.Status == FineStatus.Unpaid));
            Assert.True(await ctx.Fines.AnyAsync(f => f.Status == FineStatus.Paid));
            Assert.True(await ctx.Reservations.AnyAsync(r => r.Status == ReservationStatus.Pending));
            Assert.True(await ctx.AuditLogs.AnyAsync());
            Assert.True(await ctx.Notifications.AnyAsync(n => n.Type == NotificationType.Overdue));

            await ATLAS.Infrastructure.Seeding.DemoDataSeeder.ResetAsync(ctx);
            Assert.Equal(0, await ctx.Books.CountAsync());
            Assert.Equal(1, await ctx.Users.CountAsync());
            Assert.True(await ATLAS.Infrastructure.Seeding.DemoDataSeeder.SeedAsync(ctx, now));
        }
        finally { await drop(); }
    }
}
