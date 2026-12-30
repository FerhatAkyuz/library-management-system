using ATLAS.Application.Abstractions;
using ATLAS.Application.Common;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Fines;

public sealed record FineListItem(int Id, string MemberNumber, string MemberName, string Reason, decimal Amount, decimal Paid,
    decimal Outstanding, string Status, DateTime CreatedAtUtc);

public sealed class FineService(IAtlasDbContext db, IClock clock, ICurrentUser user, AuditWriter audit)
{
    public async Task<List<FineListItem>> ListAsync(bool openOnly, CancellationToken ct = default)
    {
        var q = db.Fines.AsNoTracking().AsQueryable();
        if (openOnly) q = q.Where(f => f.Status == FineStatus.Unpaid || f.Status == FineStatus.PartiallyPaid);
        var rows = await q.OrderByDescending(f => f.CreatedAtUtc).Take(2000).Select(f => new
        {
            f.Id, f.Member.MemberNumber, f.Member.FullName, f.Reason, f.Amount, f.Status, f.CreatedAtUtc,
            Paid = f.Payments.Sum(p => (decimal?)p.Amount) ?? 0m
        }).ToListAsync(ct);
        return rows.Select(r => new FineListItem(r.Id, r.MemberNumber, r.FullName, r.Reason, r.Amount, r.Paid,
            r.Status == FineStatus.Waived ? 0m : r.Amount - r.Paid, r.Status.ToString(), r.CreatedAtUtc)).ToList();
    }

    public async Task<Result> PayAsync(int fineId, decimal amount, PaymentMethod method, CancellationToken ct = default)
    {
        if (!user.IsAuthenticated || user.UserId is null) return Result.Fail("Not signed in.");
        if (amount <= 0) return Result.Fail("Amount must be greater than zero.");
        amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var fine = await db.Fines.Include(f => f.Payments).FirstOrDefaultAsync(f => f.Id == fineId, ct);
        if (fine is null) return Result.Fail("Fine not found.");
        if (fine.Status is FineStatus.Paid or FineStatus.Waived) return Result.Fail("Fine is already settled.");
        var outstanding = fine.Amount - fine.Payments.Sum(p => p.Amount);
        if (amount > outstanding) return Result.Fail($"Amount exceeds the outstanding balance ({outstanding:0.00}).");

        fine.Payments.Add(new FinePayment { Amount = amount, Method = method, PaidAtUtc = clock.UtcNow, ReceivedByUserId = user.UserId.Value });
        fine.Status = amount == outstanding ? FineStatus.Paid : FineStatus.PartiallyPaid;
        audit.Add("FinePayment", "Fine", fine.Id, $"{amount:0.00} received ({method}). Status {fine.Status}.");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Result.Fail("The fine was changed by someone else. Refresh and retry."); }
        return Result.Ok();
    }

    /// <summary>Waives the remaining balance. Librarian or Administrator only; a reason is mandatory.</summary>
    public async Task<Result> WaiveAsync(int fineId, string reason, CancellationToken ct = default)
    {
        if (!(user.IsInRole(RoleNames.Administrator) || user.IsInRole(RoleNames.Librarian))) return Result.Fail("Only librarians or administrators can waive fines.");
        if (string.IsNullOrWhiteSpace(reason)) return Result.Fail("A reason is required.");
        var fine = await db.Fines.FirstOrDefaultAsync(f => f.Id == fineId, ct);
        if (fine is null) return Result.Fail("Fine not found.");
        if (fine.Status is FineStatus.Paid or FineStatus.Waived) return Result.Fail("Fine is already settled.");
        fine.Status = FineStatus.Waived; fine.WaivedByUserId = user.UserId; fine.WaiverReason = reason.Trim();
        audit.Add("FineWaived", "Fine", fine.Id, $"Waived: {reason.Trim()}");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
