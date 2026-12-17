using SkillProof.Application.Abstractions;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Common.Services;

internal sealed class AuditService(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IAuditService
{
    public void Log(string action, string entityType, object? entityId = null, string? details = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUser.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            Details = details is { Length: > 2000 } ? details[..2000] : details,
            IpAddress = currentUser.IpAddress,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        });
}

internal sealed class Notifier(IAppDbContext db) : INotifier
{
    public void Notify(Guid userId, NotificationType type, string title, string message, Guid? relatedEntityId = null) =>
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Type = type,
            Title = title,
            Message = message,
            RelatedEntityId = relatedEntityId
        });
}
