using ATLAS.Application.Abstractions;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Notifications;

public sealed record NotificationItem(int Id, DateTime CreatedAtUtc, string Type, string Title, string Message, bool IsRead);

public sealed class NotificationService(IAtlasDbContext db, IClock clock)
{
    /// <summary>Creates one Overdue notification per overdue loan (idempotent). Returns how many were created.</summary>
    public async Task<int> RefreshOverdueAlertsAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var overdue = await db.Loans.AsNoTracking().Where(l => l.ReturnedAtUtc == null && l.DueAtUtc < now)
            .Select(l => new { l.Id, l.BookCopy.Book.Title, l.Member.FullName, l.DueAtUtc }).ToListAsync(ct);
        if (overdue.Count == 0) return 0;
        var existing = await db.Notifications.AsNoTracking().Where(n => n.Type == NotificationType.Overdue).Select(n => n.Message).ToListAsync(ct);
        var created = 0;
        foreach (var l in overdue)
        {
            var tag = $"[loan:{l.Id}]";
            if (existing.Any(m => m.Contains(tag))) continue;
            db.Notifications.Add(new Notification
            {
                Type = NotificationType.Overdue, Title = "Overdue loan",
                Message = $"'{l.Title}' borrowed by {l.FullName} was due {l.DueAtUtc:yyyy-MM-dd}. {tag}"
            });
            created++;
        }
        if (created > 0) await db.SaveChangesAsync(ct);
        return created;
    }

    public async Task<int> UnreadCountAsync(CancellationToken ct = default) => await db.Notifications.CountAsync(n => !n.IsRead, ct);

    public async Task<List<NotificationItem>> ListAsync(CancellationToken ct = default) =>
        await db.Notifications.AsNoTracking().OrderByDescending(n => n.CreatedAtUtc).Take(500)
            .Select(n => new NotificationItem(n.Id, n.CreatedAtUtc, n.Type.ToString(), n.Title, n.Message, n.IsRead)).ToListAsync(ct);

    public async Task MarkAllReadAsync(CancellationToken ct = default)
    {
        var unread = await db.Notifications.Where(n => !n.IsRead).ToListAsync(ct);
        foreach (var n in unread) n.IsRead = true;
        await db.SaveChangesAsync(ct);
    }
}
