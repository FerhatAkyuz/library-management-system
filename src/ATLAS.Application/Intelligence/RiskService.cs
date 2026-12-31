using ATLAS.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Intelligence;

public sealed record MemberRisk(int MemberId, string MemberNumber, string Member, int TotalLoans, int LateReturns, int OverdueNow,
    double Score, string Level, string Explanation);

/// <summary>
/// Transparent heuristic, not a trained model: a smoothed late-return rate from the member's real loan history.
/// score = 100 * (lateReturns + 2 * currentlyOverdue + 0.3) / (loans + 2), capped at 100.
/// The +0.3 and +2 terms keep members with very little history from jumping to extremes.
/// </summary>
public sealed class RiskService(IAtlasDbContext db, IClock clock)
{
    public const double HighThreshold = 45, MediumThreshold = 20;

    public async Task<List<MemberRisk>> ListAsync(int take = 200, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var loans = await db.Loans.AsNoTracking()
            .Select(l => new { l.MemberId, l.DueAtUtc, l.ReturnedAtUtc }).ToListAsync(ct);
        var members = await db.Members.AsNoTracking().Select(m => new { m.Id, m.MemberNumber, m.FullName }).ToListAsync(ct);
        var byMember = loans.GroupBy(l => l.MemberId).ToDictionary(g => g.Key, g => g.ToList());
        var result = new List<MemberRisk>();
        foreach (var m in members)
        {
            if (!byMember.TryGetValue(m.Id, out var ls)) continue;
            result.Add(Score(m.Id, m.MemberNumber, m.FullName, ls.Count,
                ls.Count(l => l.ReturnedAtUtc != null && l.ReturnedAtUtc > l.DueAtUtc),
                ls.Count(l => l.ReturnedAtUtc == null && l.DueAtUtc < now)));
        }
        return result.OrderByDescending(r => r.Score).ThenBy(r => r.Member).Take(take).ToList();
    }

    public async Task<MemberRisk?> ForMemberAsync(int memberId, CancellationToken ct = default)
    {
        var m = await db.Members.AsNoTracking().FirstOrDefaultAsync(x => x.Id == memberId, ct);
        if (m is null) return null;
        var now = clock.UtcNow;
        var ls = await db.Loans.AsNoTracking().Where(l => l.MemberId == memberId).Select(l => new { l.DueAtUtc, l.ReturnedAtUtc }).ToListAsync(ct);
        return Score(m.Id, m.MemberNumber, m.FullName, ls.Count,
            ls.Count(l => l.ReturnedAtUtc != null && l.ReturnedAtUtc > l.DueAtUtc), ls.Count(l => l.ReturnedAtUtc == null && l.DueAtUtc < now));
    }

    public static MemberRisk Score(int id, string number, string name, int total, int late, int overdueNow)
    {
        var score = Math.Min(100, Math.Round(100.0 * (late + 2.0 * overdueNow + 0.3) / (total + 2), 1));
        var level = score >= HighThreshold ? "High" : score >= MediumThreshold ? "Medium" : "Low";
        var explanation = total == 0 ? "No loan history yet."
            : $"{late} late return(s) in {total} loan(s)" + (overdueNow > 0 ? $", {overdueNow} overdue right now" : "") + ".";
        return new MemberRisk(id, number, name, total, late, overdueNow, score, level, explanation);
    }
}
