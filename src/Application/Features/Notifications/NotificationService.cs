using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;

namespace SkillProof.Application.Features.Notifications;

internal sealed class NotificationService(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock) : INotificationService
{
    public Task<PagedResult<NotificationDto>> GetAsync(NotificationQuery q, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var query = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (q.UnreadOnly) query = query.Where(n => !n.IsRead);
        return query.OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Title, n.Message, n.RelatedEntityId, n.IsRead, n.CreatedAt))
            .ToPagedAsync(q, ct);
    }

    public Task<int> GetUnreadCountAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        return db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);
    }

    public async Task MarkReadAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct)
                ?? throw new NotFoundException("Notification", id);
        if (n.IsRead) return;
        n.IsRead = true;
        n.ReadAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var now = clock.GetUtcNow().UtcDateTime;
        var unread = await db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        foreach (var n in unread) { n.IsRead = true; n.ReadAt = now; }
        await db.SaveChangesAsync(ct);
    }
}
