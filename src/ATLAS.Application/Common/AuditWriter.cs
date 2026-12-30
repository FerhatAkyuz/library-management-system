using ATLAS.Application.Abstractions;
using ATLAS.Domain.Entities;

namespace ATLAS.Application.Common;

/// <summary>Adds audit rows to the current unit of work. Callers save. Never pass secrets in details.</summary>
public sealed class AuditWriter(IAtlasDbContext db, ICurrentUser user, IClock clock)
{
    public void Add(string action, string entityType, object? entityId, string details, string? usernameOverride = null, int? userIdOverride = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userIdOverride ?? user.UserId,
            Username = usernameOverride ?? user.Username,
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            Details = details.Length > 1000 ? details[..1000] : details,
            OccurredAtUtc = clock.UtcNow
        });
    }
}
