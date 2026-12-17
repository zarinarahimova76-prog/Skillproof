using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Abstractions;

/// <summary>Запись в журнал аудита. Запись добавляется в контекст и сохраняется вместе с бизнес-операцией.</summary>
public interface IAuditService
{
    void Log(string action, string entityType, object? entityId = null, string? details = null);
}

public interface INotifier
{
    /// <summary>Добавляет уведомление в контекст (сохраняется вместе с бизнес-операцией).</summary>
    void Notify(Guid userId, NotificationType type, string title, string message, Guid? relatedEntityId = null);
}
