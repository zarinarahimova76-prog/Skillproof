using SkillProof.Application.Common.Models;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Notifications;

public sealed record NotificationDto(Guid Id, NotificationType Type, string Title, string Message, Guid? RelatedEntityId, bool IsRead, DateTime CreatedAt);
public sealed record NotificationQuery : PagedQuery { public bool UnreadOnly { get; init; } }

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> GetAsync(NotificationQuery query, CancellationToken ct);
    Task<int> GetUnreadCountAsync(CancellationToken ct);
    Task MarkReadAsync(Guid id, CancellationToken ct);
    Task MarkAllReadAsync(CancellationToken ct);
}
