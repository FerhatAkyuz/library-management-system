using ATLAS.Application.Abstractions;
using ATLAS.Application.Common;
using ATLAS.Application.Settings;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Reservations;

public sealed record ReservationListItem(int Id, string Title, string MemberNumber, string MemberName, DateTime ReservedAtUtc,
    DateTime? ExpiresAtUtc, string Status, int QueuePosition);

public sealed class ReservationService(IAtlasDbContext db, IClock clock, SettingsService settings, AuditWriter audit)
{
    public async Task<Result<int>> CreateAsync(int bookId, int memberId, CancellationToken ct = default)
    {
        var book = await db.Books.Include(b => b.Copies).FirstOrDefaultAsync(b => b.Id == bookId, ct);
        if (book is null || book.IsArchived) return Result<int>.Fail("Book not found or archived.");
        var member = await db.Members.FirstOrDefaultAsync(m => m.Id == memberId, ct);
        if (member is null || member.Status != MemberStatus.Active) return Result<int>.Fail("Member not found or not active.");
        if (book.Copies.Any(c => c.Status == CopyStatus.Available)) return Result<int>.Fail("A copy is available now; lend it directly.");
        if (!book.Copies.Any(c => c.Status is CopyStatus.OnLoan or CopyStatus.Reserved)) return Result<int>.Fail("No copies exist that could become available.");
        if (await db.Loans.AnyAsync(l => l.MemberId == memberId && l.ReturnedAtUtc == null && l.BookCopy.BookId == bookId, ct))
            return Result<int>.Fail("Member already has this book on loan.");
        if (await db.Reservations.AnyAsync(r => r.BookId == bookId && r.MemberId == memberId && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup), ct))
            return Result<int>.Fail("Member already has an open reservation for this book.");

        var r = new Reservation { BookId = bookId, MemberId = memberId, ReservedAtUtc = clock.UtcNow, Status = ReservationStatus.Pending };
        db.Reservations.Add(r);
        await db.SaveChangesAsync(ct);
        audit.Add("ReservationCreated", "Reservation", r.Id, $"'{book.Title}' for {member.MemberNumber}.");
        await db.SaveChangesAsync(ct);
        return Result<int>.Ok(r.Id);
    }

    public async Task<Result> CancelAsync(int reservationId, CancellationToken ct = default)
    {
        var r = await db.Reservations.Include(x => x.BookCopy).FirstOrDefaultAsync(x => x.Id == reservationId, ct);
        if (r is null) return Result.Fail("Reservation not found.");
        if (r.Status is not (ReservationStatus.Pending or ReservationStatus.ReadyForPickup)) return Result.Fail("Reservation is already closed.");
        var wasReady = r.Status == ReservationStatus.ReadyForPickup;
        r.Status = ReservationStatus.Cancelled;
        if (wasReady && r.BookCopy is not null) await ReleaseHeldCopyAsync(r, ct);
        audit.Add("ReservationCancelled", "Reservation", r.Id, "Cancelled.");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    /// <summary>Expires ready-for-pickup reservations whose hold time passed and passes the copy on. Returns how many expired.</summary>
    public async Task<int> ExpireOverdueAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var stale = await db.Reservations.Include(r => r.BookCopy)
            .Where(r => r.Status == ReservationStatus.ReadyForPickup && r.ExpiresAtUtc != null && r.ExpiresAtUtc < now).ToListAsync(ct);
        foreach (var r in stale)
        {
            r.Status = ReservationStatus.Expired;
            await ReleaseHeldCopyAsync(r, ct);
            audit.Add("ReservationExpired", "Reservation", r.Id, "Pickup window passed.");
        }
        if (stale.Count > 0) await db.SaveChangesAsync(ct);
        return stale.Count;
    }

    private async Task ReleaseHeldCopyAsync(Reservation closed, CancellationToken ct)
    {
        var copy = closed.BookCopy;
        if (copy is null) return;
        var next = await db.Reservations.Where(x => x.BookId == closed.BookId && x.Status == ReservationStatus.Pending && x.Id != closed.Id)
            .OrderBy(x => x.ReservedAtUtc).FirstOrDefaultAsync(ct);
        if (next is null) { copy.Status = CopyStatus.Available; return; }
        var hold = await settings.GetIntAsync(SettingKeys.ReservationHoldDays, ct);
        next.Status = ReservationStatus.ReadyForPickup;
        next.BookCopyId = copy.Id;
        next.ExpiresAtUtc = clock.UtcNow.AddDays(hold);
        copy.Status = CopyStatus.Reserved;
    }

    public async Task<List<ReservationListItem>> ListAsync(bool openOnly, CancellationToken ct = default)
    {
        var q = db.Reservations.AsNoTracking().AsQueryable();
        if (openOnly) q = q.Where(r => r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup);
        var rows = await q.OrderBy(r => r.BookId).ThenBy(r => r.ReservedAtUtc).Take(2000).Select(r => new
        {
            r.Id, r.BookId, r.Book.Title, r.Member.MemberNumber, r.Member.FullName, r.ReservedAtUtc, r.ExpiresAtUtc, r.Status
        }).ToListAsync(ct);
        var pos = new Dictionary<int, int>();
        return rows.Select(r =>
        {
            var p = 0;
            if (r.Status == ReservationStatus.Pending) { pos[r.BookId] = pos.GetValueOrDefault(r.BookId) + 1; p = pos[r.BookId]; }
            return new ReservationListItem(r.Id, r.Title, r.MemberNumber, r.FullName, r.ReservedAtUtc, r.ExpiresAtUtc, r.Status.ToString(), p);
        }).ToList();
    }
}
