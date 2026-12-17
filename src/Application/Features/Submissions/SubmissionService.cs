using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Assignments;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Submissions;

internal sealed class SubmissionService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles,
    IFileStorage storage, IAuditService audit, TimeProvider clock) : ISubmissionService
{
    public const int MaxAttachments = 10;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool IsStaff => currentUser.IsInRole(Roles.Admin) || currentUser.IsInRole(Roles.Evaluator);

    public async Task<SubmissionDto> CreateDraftAsync(Guid assignmentId, SubmissionContentRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var assignment = await db.TaskAssignments.Include(a => a.Submissions)
                             .FirstOrDefaultAsync(a => a.Id == assignmentId, ct) ?? throw new NotFoundException("Assignment", assignmentId);
        if (assignment.CandidateProfileId != profileId) throw new ForbiddenException();

        if (AssignmentRules.ExpireIfOverdue(assignment, Now))
        {
            await db.SaveChangesAsync(ct);
            throw new BusinessRuleException("The deadline for this task has passed.");
        }
        if (!AssignmentRules.IsWorkable(assignment.Status))
            throw new BusinessRuleException($"Submissions cannot be created while the assignment is {assignment.Status}.");
        if (assignment.Submissions.Any(s => s.Status == SubmissionStatus.Draft))
            throw new ConflictException("You already have an unsent draft for this assignment.");

        var submission = new Submission
        {
            AssignmentId = assignmentId,
            Version = assignment.Submissions.Count + 1,
            Content = r.Content?.Trim(),
            Status = SubmissionStatus.Draft
        };
        db.Submissions.Add(submission);
        if (assignment.Status == AssignmentStatus.Assigned) assignment.Status = AssignmentStatus.InProgress;
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(submission.Id, ct);
    }

    public async Task<SubmissionDto> UpdateDraftAsync(Guid id, SubmissionContentRequest r, CancellationToken ct)
    {
        var s = await GetOwnedDraftAsync(id, ct);
        s.Content = r.Content?.Trim();
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<SubmissionDto> AddLinkAsync(Guid id, AddLinkRequest r, CancellationToken ct)
    {
        var s = await GetOwnedDraftAsync(id, ct);
        await EnsureAttachmentLimitAsync(id, ct);
        db.SubmissionAttachments.Add(new SubmissionAttachment
        {
            SubmissionId = s.Id, Type = AttachmentType.Link, Url = r.Url.Trim(), FileName = r.Title?.Trim()
        });
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<SubmissionDto> AddFileAsync(Guid id, Stream content, string fileName, string contentType, CancellationToken ct)
    {
        var s = await GetOwnedDraftAsync(id, ct);
        await EnsureAttachmentLimitAsync(id, ct);

        var stored = await storage.SaveAsync(content, fileName, contentType, ct);
        try
        {
            db.SubmissionAttachments.Add(new SubmissionAttachment
            {
                SubmissionId = s.Id, Type = AttachmentType.File, FileName = stored.OriginalName,
                StoredName = stored.StoredName, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes
            });
            audit.Log("submission.file_uploaded", nameof(Submission), id, stored.OriginalName);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(stored.StoredName, CancellationToken.None); // не оставляем «осиротевших» файлов
            throw;
        }
        return await LoadDtoAsync(id, ct);
    }

    public async Task<SubmissionDto> RemoveAttachmentAsync(Guid id, Guid attachmentId, CancellationToken ct)
    {
        await GetOwnedDraftAsync(id, ct);
        var att = await db.SubmissionAttachments.FirstOrDefaultAsync(a => a.Id == attachmentId && a.SubmissionId == id, ct)
                  ?? throw new NotFoundException("Attachment", attachmentId);
        db.SubmissionAttachments.Remove(att);
        await db.SaveChangesAsync(ct);
        if (att.StoredName is not null) await storage.DeleteAsync(att.StoredName, ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<SubmissionDto> SubmitAsync(Guid id, CancellationToken ct)
    {
        var s = await GetOwnedDraftAsync(id, ct);
        var assignment = await db.TaskAssignments.FirstAsync(a => a.Id == s.AssignmentId, ct);

        if (AssignmentRules.ExpireIfOverdue(assignment, Now))
        {
            await db.SaveChangesAsync(ct);
            throw new BusinessRuleException("The deadline for this task has passed.");
        }
        var hasAttachments = await db.SubmissionAttachments.AnyAsync(a => a.SubmissionId == id, ct);
        if (string.IsNullOrWhiteSpace(s.Content) && !hasAttachments)
            throw new BusinessRuleException("A submission must contain text, a link or a file.");

        s.Status = SubmissionStatus.Submitted;
        s.SubmittedAt = Now;
        assignment.Status = AssignmentStatus.Submitted;
        audit.Log("submission.submitted", nameof(Submission), id, $"v{s.Version}");
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<SubmissionDto> GetAsync(Guid id, CancellationToken ct)
    {
        await EnsureReadAccessAsync(id, ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<IReadOnlyList<SubmissionDto>> GetForAssignmentAsync(Guid assignmentId, CancellationToken ct)
    {
        var a = await db.TaskAssignments.AsNoTracking().Include(x => x.CandidateProfile)
                    .FirstOrDefaultAsync(x => x.Id == assignmentId, ct) ?? throw new NotFoundException("Assignment", assignmentId);
        if (!IsStaff && a.CandidateProfile.UserId != currentUser.UserId) throw new ForbiddenException();

        var query = db.Submissions.AsNoTracking().Where(s => s.AssignmentId == assignmentId);
        if (IsStaff) query = query.Where(s => s.Status != SubmissionStatus.Draft); // черновики кандидата не видны проверяющим
        var ids = await query.OrderBy(s => s.Version).Select(s => s.Id).ToListAsync(ct);
        var result = new List<SubmissionDto>();
        foreach (var id in ids) result.Add(await LoadDtoAsync(id, ct));
        return result;
    }

    public async Task<FileDownload> DownloadAsync(Guid submissionId, Guid attachmentId, CancellationToken ct)
    {
        await EnsureReadAccessAsync(submissionId, ct);
        var att = await db.SubmissionAttachments.AsNoTracking()
                      .FirstOrDefaultAsync(a => a.Id == attachmentId && a.SubmissionId == submissionId && a.Type == AttachmentType.File, ct)
                  ?? throw new NotFoundException("Attachment", attachmentId);
        var stream = await storage.OpenReadAsync(att.StoredName!, ct);
        return new FileDownload(stream, att.FileName ?? "file", att.ContentType ?? "application/octet-stream");
    }

    public async Task<PagedResult<ReviewQueueItemDto>> GetReviewQueueAsync(ReviewQueueQuery q, CancellationToken ct)
    {
        if (!IsStaff) throw new ForbiddenException();
        var status = q.Status ?? SubmissionStatus.Submitted;
        var userId = currentUser.RequiredUserId();
        var isAdmin = currentUser.IsInRole(Roles.Admin);

        var query = db.Submissions.AsNoTracking().Where(s => s.Status == status);
        if (q.TaskId.HasValue) query = query.Where(s => s.Assignment.TaskId == q.TaskId);
        // Проверяющий видит в очереди «в работе» только свои проверки.
        if (!isAdmin && status != SubmissionStatus.Submitted)
            query = query.Where(s => s.Assessment != null && s.Assessment.EvaluatorId == userId);

        query = q.Descending ? query.OrderByDescending(s => s.SubmittedAt) : query.OrderBy(s => s.SubmittedAt);
        return await query.Select(s => new ReviewQueueItemDto(
            s.Id, s.AssignmentId, s.Assignment.TaskId, s.Assignment.Task.Title, s.Assignment.Task.Difficulty,
            s.Assignment.CandidateProfileId,
            s.Assignment.CandidateProfile.User.FirstName + " " + s.Assignment.CandidateProfile.User.LastName,
            s.Version, s.Status, s.SubmittedAt,
            s.Assessment != null ? s.Assessment.Id : null,
            s.Assessment != null ? s.Assessment.Evaluator.FirstName + " " + s.Assessment.Evaluator.LastName : null))
            .ToPagedAsync(q, ct);
    }

    // ---- helpers ----

    private async Task<Submission> GetOwnedDraftAsync(Guid id, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var s = await db.Submissions.Include(x => x.Assignment).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Submission", id);
        if (s.Assignment.CandidateProfileId != profileId) throw new ForbiddenException();
        if (s.Status != SubmissionStatus.Draft)
            throw new BusinessRuleException("Only drafts can be modified. Create a new version after a revision request.");
        return s;
    }

    private async Task EnsureAttachmentLimitAsync(Guid id, CancellationToken ct)
    {
        if (await db.SubmissionAttachments.CountAsync(a => a.SubmissionId == id, ct) >= MaxAttachments)
            throw new BusinessRuleException($"A submission can have at most {MaxAttachments} attachments.");
    }

    /// <summary>Читать отправку может её автор, проверяющие (кроме черновиков) и администратор.</summary>
    private async Task EnsureReadAccessAsync(Guid id, CancellationToken ct)
    {
        var s = await db.Submissions.AsNoTracking().Include(x => x.Assignment).ThenInclude(a => a.CandidateProfile)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Submission", id);
        if (IsStaff)
        {
            if (s.Status == SubmissionStatus.Draft) throw new NotFoundException("Submission", id);
            return;
        }
        if (s.Assignment.CandidateProfile.UserId != currentUser.UserId) throw new ForbiddenException();
    }

    private async Task<SubmissionDto> LoadDtoAsync(Guid id, CancellationToken ct)
    {
        var s = await db.Submissions.AsNoTracking()
                    .Include(x => x.Attachments).Include(x => x.Assessment)
                    .Include(x => x.Assignment).ThenInclude(a => a.Task)
                    .FirstAsync(x => x.Id == id, ct);
        var isCandidateView = !IsStaff;
        // Кандидат видит оценку и комментарий только после завершения проверки или запроса доработки.
        var visibleAssessment = s.Assessment is { Status: not AssessmentStatus.Draft } || !isCandidateView ? s.Assessment : null;
        return new SubmissionDto(
            s.Id, s.AssignmentId, s.Assignment.TaskId, s.Assignment.Task.Title, s.Version, s.Content, s.Status,
            s.CreatedAt, s.SubmittedAt,
            s.Attachments.OrderBy(a => a.CreatedAt).Select(a => new AttachmentDto(a.Id, a.Type, a.Url, a.FileName, a.ContentType, a.SizeBytes)).ToList(),
            visibleAssessment?.Id,
            visibleAssessment is { Status: AssessmentStatus.Completed } ? visibleAssessment.Percent : null,
            visibleAssessment?.Comment);
    }
}
