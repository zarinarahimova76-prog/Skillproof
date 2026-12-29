using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

using SkillProof.Application.Features.Tasks;

namespace SkillProof.Application.Features.Assignments;

internal sealed class AssignmentService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles, IAuditService audit, TimeProvider clock) : IAssignmentService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<AssignmentDto> TakeTaskAsync(Guid taskId, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var task = await db.PracticalTasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, ct)
                   ?? throw new NotFoundException("Task", taskId);
        if (task.Status != PracticalTaskStatus.Published)
            throw new BusinessRuleException("Only published tasks can be taken.");
        if (await db.TaskAssignments.AnyAsync(a => a.TaskId == taskId && a.CandidateProfileId == profileId, ct))
            throw new ConflictException("You have already taken this task.");

        var mine = await db.TaskAssignments.Where(a => a.CandidateProfileId == profileId).ToListAsync(ct);
        foreach (var a in mine) AssignmentRules.ExpireIfOverdue(a, Now);
        if (mine.Count(a => AssignmentRules.IsWorkable(a.Status)) >= AssignmentRules.MaxActiveAssignments)
            throw new BusinessRuleException($"You cannot have more than {AssignmentRules.MaxActiveAssignments} active tasks at the same time.");

        var now = Now;
        var assignment = new TaskAssignment
        {
            TaskId = taskId,
            CandidateProfileId = profileId,
            Status = AssignmentStatus.Assigned,
            AssignedAt = now,
            DueAt = now.AddDays(task.DurationDays)
        };
        db.TaskAssignments.Add(assignment);
        audit.Log("assignment.created", nameof(TaskAssignment), assignment.Id, $"task={taskId}");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("You have already taken this task."); }
        return await LoadAsync(assignment.Id, ct);
    }

    public async Task<PagedResult<AssignmentDto>> GetMineAsync(AssignmentSearchQuery q, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        await ExpireOverdueAsync(profileId, ct);

        var query = db.TaskAssignments.AsNoTracking().Where(a => a.CandidateProfileId == profileId);
        if (q.Status.HasValue) query = query.Where(a => a.Status == q.Status);
        if (q.TaskId.HasValue) query = query.Where(a => a.TaskId == q.TaskId);
        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("duedate", false) => query.OrderBy(a => a.DueAt),
            ("duedate", true) => query.OrderByDescending(a => a.DueAt),
            ("assignedat", false) => query.OrderBy(a => a.AssignedAt),
            _ => query.OrderByDescending(a => a.AssignedAt)
        };
        return await query.Select(Projection).ToPagedAsync(q, ct);
    }

    public async Task<AssignmentDto> GetAsync(Guid id, CancellationToken ct)
    {
        var a = await db.TaskAssignments.Include(x => x.CandidateProfile).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Assignment", id);
        EnsureAccess(a);
        if (AssignmentRules.ExpireIfOverdue(a, Now)) await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    public async Task<AssignmentDto> CancelAsync(Guid id, CancellationToken ct)
    {
        var a = await GetOwnedAsync(id, ct);
        if (!AssignmentRules.IsWorkable(a.Status))
            throw new BusinessRuleException("Only active assignments can be cancelled.");
        a.Status = AssignmentStatus.Cancelled;
        audit.Log("assignment.cancelled", nameof(TaskAssignment), id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    public async Task<AssignmentDto> RestartAsync(Guid id, CancellationToken ct)
    {
        var a = await GetOwnedAsync(id, ct);
        var task = await db.PracticalTasks.AsNoTracking().FirstAsync(t => t.Id == a.TaskId, ct);
        if (a.Status is not (AssignmentStatus.Expired or AssignmentStatus.Cancelled))
            throw new BusinessRuleException("Only expired or cancelled assignments can be restarted.");
        if (task.Status != PracticalTaskStatus.Published)
            throw new BusinessRuleException("The task is no longer available.");

        var active = await db.TaskAssignments.CountAsync(x => x.CandidateProfileId == a.CandidateProfileId
            && (x.Status == AssignmentStatus.Assigned || x.Status == AssignmentStatus.InProgress || x.Status == AssignmentStatus.RevisionRequested)
            && x.DueAt >= Now, ct);
        if (active >= AssignmentRules.MaxActiveAssignments)
            throw new BusinessRuleException($"You cannot have more than {AssignmentRules.MaxActiveAssignments} active tasks at the same time.");

        var now = Now;
        a.Status = AssignmentStatus.Assigned;
        a.AssignedAt = now;
        a.DueAt = now.AddDays(task.DurationDays);
        audit.Log("assignment.restarted", nameof(TaskAssignment), id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    // ---- helpers ----

    private async Task<TaskAssignment> GetOwnedAsync(Guid id, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var a = await db.TaskAssignments.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Assignment", id);
        if (a.CandidateProfileId != profileId) throw new ForbiddenException();
        AssignmentRules.ExpireIfOverdue(a, Now);
        return a;
    }

    /// <summary>Resource-based authorization: назначение видит владелец-кандидат, проверяющие и администратор.</summary>
    private void EnsureAccess(TaskAssignment a)
    {
        if (currentUser.IsInRole(Roles.Admin) || currentUser.IsInRole(Roles.Evaluator)) return;
        if (a.CandidateProfile.UserId != currentUser.UserId) throw new ForbiddenException();
    }

    private async Task ExpireOverdueAsync(Guid profileId, CancellationToken ct)
    {
        var now = Now;
        var overdue = await db.TaskAssignments.Where(a => a.CandidateProfileId == profileId && a.DueAt < now
            && (a.Status == AssignmentStatus.Assigned || a.Status == AssignmentStatus.InProgress || a.Status == AssignmentStatus.RevisionRequested))
            .ToListAsync(ct);
        if (overdue.Count == 0) return;
        foreach (var a in overdue) a.Status = AssignmentStatus.Expired;
        await db.SaveChangesAsync(ct);
    }

    private async Task<AssignmentDto> LoadAsync(Guid id, CancellationToken ct) =>
        await db.TaskAssignments.AsNoTracking().Where(a => a.Id == id).Select(Projection).FirstAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<TaskAssignment, AssignmentDto>> Projection = a => new AssignmentDto(
        a.Id, a.TaskId, a.Task.Title, a.Task.Difficulty, a.Status,
        a.CandidateProfileId, a.CandidateProfile.User.FirstName + " " + a.CandidateProfile.User.LastName,
        a.AssignedAt, a.DueAt, a.CompletedAt,
        a.Submissions.Count(s => s.Status != SubmissionStatus.Draft),
        a.Status == AssignmentStatus.Completed
            ? a.Submissions.Where(s => s.Assessment != null && s.Assessment.Status == AssessmentStatus.Completed)
                .Select(s => (double?)s.Assessment!.Percent).FirstOrDefault()
            : null,
        a.Task.Translations.Select(x => new LocalizedTitleDto(x.Language, x.Title)).ToList());
}
