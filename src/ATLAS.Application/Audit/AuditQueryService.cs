using ATLAS.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Audit;

public sealed record AuditItem(long Id, DateTime OccurredAtUtc, string Username, string Action, string EntityType, string? EntityId, string Details);

public sealed class AuditQueryService(IAtlasDbContext db)
{
    public async Task<List<AuditItem>> ListAsync(DateTime? fromUtc, DateTime? toUtc, string? text, CancellationToken ct = default)
    {
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (fromUtc is { } f) q = q.Where(a => a.OccurredAtUtc >= f);
        if (toUtc is { } t) q = q.Where(a => a.OccurredAtUtc < t);
        if (!string.IsNullOrWhiteSpace(text))
        {
            var s = text.Trim();
            q = q.Where(a => a.Username.Contains(s) || a.Action.Contains(s) || a.EntityType.Contains(s) || a.Details.Contains(s));
        }
        return await q.OrderByDescending(a => a.OccurredAtUtc).Take(3000)
            .Select(a => new AuditItem(a.Id, a.OccurredAtUtc, a.Username, a.Action, a.EntityType, a.EntityId, a.Details)).ToListAsync(ct);
    }
}
