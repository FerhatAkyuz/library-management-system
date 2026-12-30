using ATLAS.Application.Abstractions;
using ATLAS.Application.Common;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Members;

public sealed record MemberListItem(int Id, string MemberNumber, string FullName, string Email, string Phone, string Status,
    int ActiveLoans, decimal UnpaidFines);

public sealed record MemberInput(int? Id, string FullName, string Email, string Phone, string Address);

public sealed class MemberService(IAtlasDbContext db, IClock clock, AuditWriter audit)
{
    public async Task<List<MemberListItem>> SearchAsync(string? text, CancellationToken ct = default)
    {
        var q = db.Members.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var t = text.Trim();
            q = q.Where(m => m.FullName.Contains(t) || m.MemberNumber.Contains(t) || m.Email.Contains(t) || m.Phone.Contains(t));
        }
        var rows = await q.OrderBy(m => m.FullName).Take(2000).Select(m => new
        {
            m.Id, m.MemberNumber, m.FullName, m.Email, m.Phone, m.Status,
            Active = m.Loans.Count(l => l.ReturnedAtUtc == null)
        }).ToListAsync(ct);

        var ids = rows.Select(r => r.Id).ToList();
        var open = await db.Fines.AsNoTracking()
            .Where(f => ids.Contains(f.MemberId) && (f.Status == FineStatus.Unpaid || f.Status == FineStatus.PartiallyPaid))
            .Select(f => new { f.MemberId, f.Amount, Paid = f.Payments.Sum(p => (decimal?)p.Amount) ?? 0m })
            .ToListAsync(ct);
        var unpaid = open.GroupBy(f => f.MemberId).ToDictionary(g => g.Key, g => g.Sum(f => f.Amount - f.Paid));

        return rows.Select(r => new MemberListItem(r.Id, r.MemberNumber, r.FullName, r.Email, r.Phone, r.Status.ToString(),
            r.Active, unpaid.TryGetValue(r.Id, out var u) ? u : 0m)).ToList();
    }

    public async Task<Result<int>> SaveAsync(MemberInput input, CancellationToken ct = default)
    {
        var name = (input.FullName ?? "").Trim();
        var email = (input.Email ?? "").Trim();
        if (name.Length < 2) return Result<int>.Fail("Full name is required.");
        if (email.Length > 0 && (!email.Contains('@') || email.Length > 200)) return Result<int>.Fail("Email is not valid.");

        Member m;
        if (input.Id is { } id)
            m = await db.Members.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Member not found.");
        else
        {
            m = new Member { RegisteredAtUtc = clock.UtcNow, MemberNumber = await NextNumberAsync(ct) };
            db.Members.Add(m);
        }
        m.FullName = name; m.Email = email; m.Phone = (input.Phone ?? "").Trim(); m.Address = (input.Address ?? "").Trim();
        await db.SaveChangesAsync(ct);
        audit.Add(input.Id is null ? "MemberCreated" : "MemberUpdated", "Member", m.Id, $"{m.MemberNumber} {m.FullName}");
        await db.SaveChangesAsync(ct);
        return Result<int>.Ok(m.Id);
    }

    private async Task<string> NextNumberAsync(CancellationToken ct)
    {
        var last = await db.Members.OrderByDescending(x => x.Id).Select(x => x.Id).FirstOrDefaultAsync(ct);
        return $"M{last + 1:D5}";
    }

    public async Task<Result> SetStatusAsync(int memberId, MemberStatus status, CancellationToken ct = default)
    {
        var m = await db.Members.FirstOrDefaultAsync(x => x.Id == memberId, ct);
        if (m is null) return Result.Fail("Member not found.");
        if (status == MemberStatus.Closed && await db.Loans.AnyAsync(l => l.MemberId == memberId && l.ReturnedAtUtc == null, ct))
            return Result.Fail("Cannot close a membership with active loans.");
        m.Status = status;
        audit.Add("MemberStatusChanged", "Member", m.Id, $"{m.MemberNumber} -> {status}");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
