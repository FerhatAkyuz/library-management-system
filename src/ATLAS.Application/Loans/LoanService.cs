using ATLAS.Application.Abstractions;
using ATLAS.Application.Common;
using ATLAS.Application.Settings;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using ATLAS.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Loans;

public sealed record LoanListItem(int Id, string Barcode, string Title, string MemberNumber, string MemberName,
    DateTime LoanedAtUtc, DateTime DueAtUtc, DateTime? ReturnedAtUtc, bool IsOverdue, int RenewalCount);

public sealed record ReturnOutcome(string Title, string MemberName, decimal FineAmount, bool ReservationActivated);

public sealed class LoanService(IAtlasDbContext db, IClock clock, ICurrentUser user, SettingsService settings, AuditWriter audit)
{
    public async Task<Result<int>> CheckoutAsync(string barcode, int memberId, CancellationToken ct = default)
    {
        if (!user.IsAuthenticated || user.UserId is null) return Result<int>.Fail("Not signed in.");
        barcode = (barcode ?? "").Trim();
        if (barcode.Length == 0) return Result<int>.Fail("Barcode is required.");

        var member = await db.Members.FirstOrDefaultAsync(m => m.Id == memberId, ct);
        if (member is null) return Result<int>.Fail("Member not found.");
        if (member.Status != MemberStatus.Active) return Result<int>.Fail($"Member is {member.Status}; loans are not allowed.");

        var now = clock.UtcNow;
        var maxLoans = await settings.GetIntAsync(SettingKeys.MaxActiveLoans, ct);
        var activeCount = await db.Loans.CountAsync(l => l.MemberId == memberId && l.ReturnedAtUtc == null, ct);
        if (activeCount >= maxLoans) return Result<int>.Fail($"Member already has the maximum of {maxLoans} active loans.");
        if (await db.Loans.AnyAsync(l => l.MemberId == memberId && l.ReturnedAtUtc == null && l.DueAtUtc < now, ct))
            return Result<int>.Fail("Member has overdue loans. Return them first.");

        var threshold = await settings.GetDecimalAsync(SettingKeys.BlockLoansAboveUnpaidFines, ct);
        var open = await db.Fines.Where(f => f.MemberId == memberId && (f.Status == FineStatus.Unpaid || f.Status == FineStatus.PartiallyPaid))
            .Select(f => new { f.Amount, Paid = f.Payments.Sum(p => (decimal?)p.Amount) ?? 0m }).ToListAsync(ct);
        var owed = open.Sum(f => f.Amount - f.Paid);
        if (owed > threshold) return Result<int>.Fail($"Member owes {owed:0.00} in fines (limit {threshold:0.00}).");

        var copy = await db.BookCopies.Include(c => c.Book).FirstOrDefaultAsync(c => c.Barcode == barcode, ct);
        if (copy is null) return Result<int>.Fail("Copy not found.");
        if (copy.Book.IsArchived) return Result<int>.Fail("Book is archived.");

        Reservation? fulfilling = null;
        if (copy.Status == CopyStatus.Reserved)
        {
            fulfilling = await db.Reservations.FirstOrDefaultAsync(r => r.BookCopyId == copy.Id && r.Status == ReservationStatus.ReadyForPickup, ct);
            if (fulfilling is null || fulfilling.MemberId != memberId) return Result<int>.Fail("Copy is held for another member.");
        }
        else if (copy.Status != CopyStatus.Available) return Result<int>.Fail($"Copy is not available (status: {copy.Status}).");

        var days = await settings.GetIntAsync(SettingKeys.LoanPeriodDays, ct);
        var loan = new Loan { BookCopyId = copy.Id, MemberId = memberId, LoanedAtUtc = now, DueAtUtc = now.AddDays(days), IssuedByUserId = user.UserId.Value };
        await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            copy.Status = CopyStatus.OnLoan;
            if (fulfilling is not null) fulfilling.Status = ReservationStatus.Fulfilled;
            db.Loans.Add(loan);
            await db.SaveChangesAsync(ct);
            audit.Add("LoanCreated", "Loan", loan.Id, $"{copy.Barcode} '{copy.Book.Title}' to {member.MemberNumber}, due {loan.DueAtUtc:yyyy-MM-dd}.");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Result<int>.Ok(loan.Id);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync(ct);
            return Result<int>.Fail("This copy was just loaned by someone else. Refresh and try again.");
        }
    }

    public async Task<Result<ReturnOutcome>> ReturnAsync(string barcode, CancellationToken ct = default)
    {
        if (!user.IsAuthenticated || user.UserId is null) return Result<ReturnOutcome>.Fail("Not signed in.");
        barcode = (barcode ?? "").Trim();
        var loan = await db.Loans.Include(l => l.BookCopy).ThenInclude(c => c.Book).Include(l => l.Member)
            .FirstOrDefaultAsync(l => l.BookCopy.Barcode == barcode && l.ReturnedAtUtc == null, ct);
        if (loan is null) return Result<ReturnOutcome>.Fail("No active loan for this barcode (already returned?).");

        var now = clock.UtcNow;
        var rate = await settings.GetDecimalAsync(SettingKeys.FineDailyRate, ct);
        var grace = await settings.GetIntAsync(SettingKeys.FineGraceDays, ct);
        var cap = await settings.GetDecimalAsync(SettingKeys.FineMaxAmount, ct);
        var fineAmount = FineCalculator.Calculate(loan.DueAtUtc, now, rate, grace, cap);

        await using var tx = await db.BeginTransactionAsync(ct);
        try
        {
            loan.ReturnedAtUtc = now;
            loan.ReturnedByUserId = user.UserId;
            var activated = false;

            var next = await db.Reservations.Where(r => r.BookId == loan.BookCopy.BookId && r.Status == ReservationStatus.Pending)
                .OrderBy(r => r.ReservedAtUtc).FirstOrDefaultAsync(ct);
            if (next is not null)
            {
                var hold = await settings.GetIntAsync(SettingKeys.ReservationHoldDays, ct);
                next.Status = ReservationStatus.ReadyForPickup;
                next.BookCopyId = loan.BookCopyId;
                next.ExpiresAtUtc = now.AddDays(hold);
                loan.BookCopy.Status = CopyStatus.Reserved;
                db.Notifications.Add(new Notification
                {
                    Title = "Reservation ready", Type = NotificationType.ReservationReady,
                    Message = $"'{loan.BookCopy.Book.Title}' is ready for member {next.MemberId} until {next.ExpiresAtUtc:yyyy-MM-dd}."
                });
                activated = true;
            }
            else loan.BookCopy.Status = CopyStatus.Available;

            if (fineAmount > 0)
                db.Fines.Add(new Fine { Loan = loan, MemberId = loan.MemberId, Amount = fineAmount, Status = FineStatus.Unpaid, Reason = $"Late return of '{loan.BookCopy.Book.Title}'." });

            audit.Add("LoanReturned", "Loan", loan.Id, $"{loan.BookCopy.Barcode} returned. Fine {fineAmount:0.00}.");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Result<ReturnOutcome>.Ok(new ReturnOutcome(loan.BookCopy.Book.Title, loan.Member.FullName, fineAmount, activated));
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return Result<ReturnOutcome>.Fail("This loan was changed by someone else (possibly already returned). Refresh.");
        }
    }

    public async Task<Result> RenewAsync(int loanId, CancellationToken ct = default)
    {
        var loan = await db.Loans.Include(l => l.BookCopy).FirstOrDefaultAsync(l => l.Id == loanId, ct);
        if (loan is null || loan.ReturnedAtUtc is not null) return Result.Fail("Active loan not found.");
        var now = clock.UtcNow;
        if (loan.DueAtUtc < now) return Result.Fail("Overdue loans cannot be renewed.");
        var max = await settings.GetIntAsync(SettingKeys.MaxRenewals, ct);
        if (loan.RenewalCount >= max) return Result.Fail($"Renewal limit ({max}) reached.");
        if (await db.Reservations.AnyAsync(r => r.BookId == loan.BookCopy.BookId && r.Status == ReservationStatus.Pending, ct))
            return Result.Fail("Another member has reserved this book.");
        loan.DueAtUtc = loan.DueAtUtc.AddDays(await settings.GetIntAsync(SettingKeys.LoanPeriodDays, ct));
        loan.RenewalCount++;
        audit.Add("LoanRenewed", "Loan", loan.Id, $"Renewal #{loan.RenewalCount}, new due {loan.DueAtUtc:yyyy-MM-dd}.");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<List<LoanListItem>> ListAsync(bool activeOnly, string? text, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var q = db.Loans.AsNoTracking().AsQueryable();
        if (activeOnly) q = q.Where(l => l.ReturnedAtUtc == null);
        if (!string.IsNullOrWhiteSpace(text))
        {
            var t = text.Trim();
            q = q.Where(l => l.BookCopy.Barcode.Contains(t) || l.BookCopy.Book.Title.Contains(t) || l.Member.FullName.Contains(t) || l.Member.MemberNumber.Contains(t));
        }
        var rows = await q.OrderByDescending(l => l.LoanedAtUtc).Take(2000).Select(l => new
        {
            l.Id, l.BookCopy.Barcode, l.BookCopy.Book.Title, l.Member.MemberNumber, l.Member.FullName,
            l.LoanedAtUtc, l.DueAtUtc, l.ReturnedAtUtc, l.RenewalCount
        }).ToListAsync(ct);
        return rows.Select(r => new LoanListItem(r.Id, r.Barcode, r.Title, r.MemberNumber, r.FullName, r.LoanedAtUtc, r.DueAtUtc,
            r.ReturnedAtUtc, r.ReturnedAtUtc is null && r.DueAtUtc < now, r.RenewalCount)).ToList();
    }
}
