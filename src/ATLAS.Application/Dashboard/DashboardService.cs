using ATLAS.Application.Abstractions;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Dashboard;

public sealed record DashboardKpis(int Titles, int Copies, int AvailableCopies, int ActiveMembers, int ActiveLoans, int OverdueLoans,
    decimal OutstandingFines, int OpenReservations);
public sealed record DuePoint(string Label, int Count);
public sealed record ActivityItem(DateTime AtUtc, string User, string Action, string Details);
public sealed record DueLoanItem(string Title, string MemberName, DateTime DueAtUtc, int DaysLeft);

public sealed class DashboardService(IAtlasDbContext db, IClock clock)
{
    public async Task<DashboardKpis> GetKpisAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var open = await db.Fines.AsNoTracking()
            .Where(f => f.Status == FineStatus.Unpaid || f.Status == FineStatus.PartiallyPaid)
            .Select(f => new { f.Amount, Paid = f.Payments.Sum(p => (decimal?)p.Amount) ?? 0m }).ToListAsync(ct);
        return new DashboardKpis(
            await db.Books.CountAsync(b => !b.IsArchived, ct),
            await db.BookCopies.CountAsync(c => c.Status != CopyStatus.Archived, ct),
            await db.BookCopies.CountAsync(c => c.Status == CopyStatus.Available, ct),
            await db.Members.CountAsync(m => m.Status == MemberStatus.Active, ct),
            await db.Loans.CountAsync(l => l.ReturnedAtUtc == null, ct),
            await db.Loans.CountAsync(l => l.ReturnedAtUtc == null && l.DueAtUtc < now, ct),
            open.Sum(f => f.Amount - f.Paid),
            await db.Reservations.CountAsync(r => r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup, ct));
    }

    /// <summary>Loans created per day for the last <paramref name="days"/> days (descriptive statistic).</summary>
    public async Task<List<DuePoint>> GetLoansPerDayAsync(int days = 14, CancellationToken ct = default)
    {
        var start = clock.UtcNow.Date.AddDays(-(days - 1));
        var dates = await db.Loans.AsNoTracking().Where(l => l.LoanedAtUtc >= start).Select(l => l.LoanedAtUtc).ToListAsync(ct);
        var byDay = dates.GroupBy(d => d.Date).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, days).Select(i => start.AddDays(i)).Select(d => new DuePoint(d.ToString("dd MMM"), byDay.GetValueOrDefault(d))).ToList();
    }

    public async Task<List<DuePoint>> GetTopCategoriesAsync(int take = 6, CancellationToken ct = default)
    {
        var rows = await db.Loans.AsNoTracking()
            .Select(l => l.BookCopy.Book.Category != null ? l.BookCopy.Book.Category.Name : "Uncategorized").ToListAsync(ct);
        return rows.GroupBy(x => x).Select(g => new DuePoint(g.Key, g.Count())).OrderByDescending(x => x.Count).Take(take).ToList();
    }

    public async Task<List<DuePoint>> GetTopBooksAsync(int take = 10, CancellationToken ct = default)
    {
        var titles = await db.Loans.AsNoTracking().Select(l => l.BookCopy.Book.Title).ToListAsync(ct);
        return titles.GroupBy(x => x).Select(g => new DuePoint(g.Key, g.Count())).OrderByDescending(x => x.Count).ThenBy(x => x.Label).Take(take).ToList();
    }

    public async Task<List<DuePoint>> GetLoansPerMonthAsync(int months = 6, CancellationToken ct = default)
    {
        var first = new DateTime(clock.UtcNow.Year, clock.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-(months - 1));
        var dates = await db.Loans.AsNoTracking().Where(l => l.LoanedAtUtc >= first).Select(l => l.LoanedAtUtc).ToListAsync(ct);
        var by = dates.GroupBy(d => new DateTime(d.Year, d.Month, 1)).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, months).Select(i => first.AddMonths(i)).Select(m => new DuePoint(m.ToString("MMM yyyy"), by.GetValueOrDefault(new DateTime(m.Year, m.Month, 1)))).ToList();
    }

    public async Task<List<ActivityItem>> GetRecentActivityAsync(int take = 12, CancellationToken ct = default) =>
        await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.OccurredAtUtc).Take(take)
            .Select(a => new ActivityItem(a.OccurredAtUtc, a.Username, a.Action, a.Details)).ToListAsync(ct);

    public async Task<List<DueLoanItem>> GetUpcomingReturnsAsync(int withinDays = 3, int take = 15, CancellationToken ct = default)
    {
        var now = clock.UtcNow; var limit = now.AddDays(withinDays);
        var rows = await db.Loans.AsNoTracking().Where(l => l.ReturnedAtUtc == null && l.DueAtUtc >= now && l.DueAtUtc <= limit)
            .OrderBy(l => l.DueAtUtc).Take(take)
            .Select(l => new { l.BookCopy.Book.Title, l.Member.FullName, l.DueAtUtc }).ToListAsync(ct);
        return rows.Select(r => new DueLoanItem(r.Title, r.FullName, r.DueAtUtc, (int)Math.Ceiling((r.DueAtUtc - now).TotalDays))).ToList();
    }

    public async Task<List<DueLoanItem>> GetOverdueAsync(int take = 15, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var rows = await db.Loans.AsNoTracking().Where(l => l.ReturnedAtUtc == null && l.DueAtUtc < now)
            .OrderBy(l => l.DueAtUtc).Take(take)
            .Select(l => new { l.BookCopy.Book.Title, l.Member.FullName, l.DueAtUtc }).ToListAsync(ct);
        return rows.Select(r => new DueLoanItem(r.Title, r.FullName, r.DueAtUtc, -(int)Math.Floor((now - r.DueAtUtc).TotalDays))).ToList();
    }
}
