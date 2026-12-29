using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Tasks;

internal sealed class PracticalTaskService(
    IAppDbContext db, ICurrentUser currentUser, ITransactionRunner tx, IAuditService audit, TimeProvider clock) : IPracticalTaskService
{
    private bool IsAdmin => currentUser.IsInRole(Roles.Admin);
    private bool IsStaff => IsAdmin || currentUser.IsInRole(Roles.Evaluator);

    public async Task<PagedResult<TaskListItemDto>> SearchAsync(TaskSearchQuery q, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var query = db.PracticalTasks.AsNoTracking().AsQueryable();

        if (!IsStaff)
        {
            query = query.Where(t => t.Status == PracticalTaskStatus.Published);
        }
        else
        {
            // Evaluator видит опубликованные задания и свои черновики/архив; Admin — всё.
            if (!IsAdmin) query = query.Where(t => t.Status == PracticalTaskStatus.Published || t.AuthorId == userId);
            if (q.Status.HasValue) query = query.Where(t => t.Status == q.Status);
            if (q.MineOnly) query = query.Where(t => t.AuthorId == userId);
        }

        if (q.Difficulty.HasValue) query = query.Where(t => t.Difficulty == q.Difficulty);
        if (q.ProfessionId.HasValue) query = query.Where(t => t.ProfessionId == q.ProfessionId);
        if (q.SkillId.HasValue) query = query.Where(t => t.Skills.Any(s => s.SkillId == q.SkillId));
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(t => t.Title.ToLower().Contains(term) || t.Description.ToLower().Contains(term)
                                     || t.Translations.Any(x => x.Title.ToLower().Contains(term) || x.Description.ToLower().Contains(term)));
        }

        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("title", true) => query.OrderByDescending(t => t.Title),
            ("title", false) => query.OrderBy(t => t.Title),
            ("difficulty", true) => query.OrderByDescending(t => t.Difficulty).ThenBy(t => t.Title),
            ("difficulty", false) => query.OrderBy(t => t.Difficulty).ThenBy(t => t.Title),
            ("publishedat", false) => query.OrderBy(t => t.PublishedAt),
            ("createdat", false) => query.OrderBy(t => t.CreatedAt),
            ("createdat", true) => query.OrderByDescending(t => t.CreatedAt),
            _ => query.OrderByDescending(t => t.PublishedAt ?? t.CreatedAt)
        };

        return await query.Select(t => new TaskListItemDto(
                t.Id, t.Title, t.Difficulty, t.Profession != null ? t.Profession.Name : null, t.Status, t.DurationDays,
                t.Skills.Select(s => s.Skill.Name).ToList(), t.CreatedAt, t.PublishedAt,
                t.Translations.Select(x => new LocalizedTitleDto(x.Language, x.Title)).ToList()))
            .ToPagedAsync(q, ct);
    }

    public async Task<PracticalTaskDto> GetAsync(Guid id, CancellationToken ct)
    {
        var task = await LoadAsync(id, ct);
        var userId = currentUser.RequiredUserId();

        if (IsAdmin) return task;
        if (IsStaff)
        {
            if (task.Status != PracticalTaskStatus.Published && task.AuthorId != userId) throw new NotFoundException("Task", id);
            return task;
        }

        // Кандидат: опубликованные или те, что он уже получил (даже если потом архивированы).
        if (task.Status == PracticalTaskStatus.Published) return task;
        var hasAssignment = await db.TaskAssignments.AnyAsync(a => a.TaskId == id && a.CandidateProfile.UserId == userId, ct);
        return hasAssignment ? task : throw new NotFoundException("Task", id);
    }

    public async Task<PracticalTaskDto> CreateAsync(PracticalTaskRequest r, CancellationToken ct)
    {
        var task = new PracticalTask { AuthorId = currentUser.RequiredUserId(), Status = PracticalTaskStatus.Draft };
        await ApplyFullAsync(task, r, ct);
        await tx.ExecuteAsync(async token =>
        {
            db.PracticalTasks.Add(task);
            audit.Log("task.created", nameof(PracticalTask), task.Id, task.Title);
            await db.SaveChangesAsync(token);
        }, ct);
        return await LoadAsync(task.Id, ct);
    }

    public async Task<PracticalTaskDto> UpdateAsync(Guid id, PracticalTaskRequest r, CancellationToken ct)
    {
        var task = await db.PracticalTasks.Include(t => t.Skills).Include(t => t.Criteria).Include(t => t.Translations)
                       .FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Task", id);
        EnsureCanEdit(task);
        if (task.Status != PracticalTaskStatus.Draft)
            throw new BusinessRuleException("Skills, criteria and difficulty can be changed only while the task is a draft. Use the content endpoint for text edits.");

        await tx.ExecuteAsync(async token =>
        {
            db.AssessmentCriteria.RemoveRange(task.Criteria.ToList());
            db.TaskTranslations.RemoveRange(task.Translations.ToList()); // перевод старого текста больше не верен
            await ApplyFullAsync(task, r, token);
            audit.Log("task.updated", nameof(PracticalTask), id);
            await db.SaveChangesAsync(token);
        }, ct);
        return await LoadAsync(id, ct);
    }

    public async Task<PracticalTaskDto> UpdateContentAsync(Guid id, UpdateTaskContentRequest r, CancellationToken ct)
    {
        var task = await db.PracticalTasks.Include(t => t.Translations).FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Task", id);
        EnsureCanEdit(task);
        if (task.Status == PracticalTaskStatus.Archived) throw new BusinessRuleException("Archived tasks cannot be edited.");
        // Перевод старого текста больше не верен: лучше показать русский, чем разные условия на разных языках.
        if (task.Title != r.Title.Trim() || task.Description != r.Description.Trim() || task.Instructions != r.Instructions?.Trim())
            db.TaskTranslations.RemoveRange(task.Translations.ToList());
        task.Title = r.Title.Trim();
        task.Description = r.Description.Trim();
        task.Instructions = r.Instructions?.Trim();
        audit.Log("task.content_updated", nameof(PracticalTask), id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    public async Task<PracticalTaskDto> PublishAsync(Guid id, CancellationToken ct)
    {
        var task = await db.PracticalTasks.Include(t => t.Skills).Include(t => t.Criteria)
                       .FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Task", id);
        EnsureCanEdit(task);
        if (task.Status != PracticalTaskStatus.Draft) throw new BusinessRuleException("Only draft tasks can be published.");
        if (task.Skills.Count == 0) throw new BusinessRuleException("A task needs at least one skill to be published.");
        if (task.Criteria.Count == 0) throw new BusinessRuleException("A task needs at least one assessment criterion to be published.");

        task.Status = PracticalTaskStatus.Published;
        task.PublishedAt = clock.GetUtcNow().UtcDateTime;
        audit.Log("task.published", nameof(PracticalTask), id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    public async Task<PracticalTaskDto> ArchiveAsync(Guid id, CancellationToken ct)
    {
        var task = await db.PracticalTasks.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Task", id);
        EnsureCanEdit(task);
        if (task.Status == PracticalTaskStatus.Archived) throw new BusinessRuleException("Task is already archived.");
        task.Status = PracticalTaskStatus.Archived;
        task.ArchivedAt = clock.GetUtcNow().UtcDateTime;
        audit.Log("task.archived", nameof(PracticalTask), id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    // ---- helpers ----

    /// <summary>Resource-based authorization: править задание может его автор или администратор.</summary>
    private void EnsureCanEdit(PracticalTask task)
    {
        if (!IsAdmin && task.AuthorId != currentUser.RequiredUserId())
            throw new ForbiddenException("Only the author or an administrator can modify this task.");
    }

    private async Task ApplyFullAsync(PracticalTask task, PracticalTaskRequest r, CancellationToken ct)
    {
        if (r.ProfessionId.HasValue && !await db.Professions.AnyAsync(p => p.Id == r.ProfessionId && p.IsActive, ct))
            throw new ValidationFailedException(nameof(r.ProfessionId), "Profession does not exist.");

        var skillIds = r.SkillIds.Distinct().ToList();
        var found = await db.Skills.Where(s => skillIds.Contains(s.Id) && s.IsActive).Select(s => s.Id).ToListAsync(ct);
        if (found.Count != skillIds.Count) throw new ValidationFailedException(nameof(r.SkillIds), "Some skills do not exist or are inactive.");

        foreach (var c in r.Criteria.Where(c => c.SkillId.HasValue))
            if (!skillIds.Contains(c.SkillId!.Value))
                throw new ValidationFailedException(nameof(r.Criteria), $"Criterion '{c.Name}' references a skill that is not part of the task.");

        task.Title = r.Title.Trim();
        task.Description = r.Description.Trim();
        task.Instructions = r.Instructions?.Trim();
        task.Difficulty = r.Difficulty;
        task.ProfessionId = r.ProfessionId;
        task.DurationDays = r.DurationDays;

        // Навыки обновляются разницей множеств (составной ключ не должен удаляться и добавляться одновременно).
        foreach (var obsolete in task.Skills.Where(s => !skillIds.Contains(s.SkillId)).ToList())
        {
            db.TaskSkills.Remove(obsolete);
        }
        foreach (var sid in skillIds.Where(sid => task.Skills.All(s => s.SkillId != sid)).ToList())
            db.TaskSkills.Add(new TaskSkill { Task = task, SkillId = sid });
        var order = 1;
        foreach (var c in r.Criteria)
            db.AssessmentCriteria.Add(new AssessmentCriterion
            {
                Task = task, Name = c.Name.Trim(), Description = c.Description?.Trim(), MaxScore = c.MaxScore,
                SkillId = c.SkillId, Order = order++
            });
    }

    private async Task<PracticalTaskDto> LoadAsync(Guid id, CancellationToken ct)
    {
        var t = await db.PracticalTasks.AsNoTracking().Where(x => x.Id == id)
                    .Include(x => x.Profession).Include(x => x.Author)
                    .Include(x => x.Skills).ThenInclude(s => s.Skill)
                    .Include(x => x.Criteria).ThenInclude(c => c.Skill)
                    .Include(x => x.Translations)
                    .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Task", id);
        return TaskMapper.ToDto(t);
    }
}

internal static class TaskMapper
{
    public static PracticalTaskDto ToDto(PracticalTask t) => new(
        t.Id, t.Title, t.Description, t.Instructions, t.Difficulty, t.ProfessionId, t.Profession?.Name, t.Status,
        t.AuthorId, t.Author.FullName, t.DurationDays, t.PublishedAt, t.CreatedAt,
        t.Criteria.Sum(c => c.MaxScore),
        t.Skills.Select(s => new TaskSkillDto(s.SkillId, s.Skill.Name)).OrderBy(s => s.Name).ToList(),
        t.Criteria.OrderBy(c => c.Order).Select(c => new CriterionDto(c.Id, c.Name, c.Description, c.MaxScore, c.Order, c.SkillId, c.Skill?.Name)).ToList(),
        t.Translations.OrderBy(x => x.Language).Select(x => new TaskTranslationDto(x.Language, x.Title, x.Description, x.Instructions,
            x.Criteria.Select(c => new CriterionTranslationDto(c.Name, c.Description)).ToList())).ToList());
}
