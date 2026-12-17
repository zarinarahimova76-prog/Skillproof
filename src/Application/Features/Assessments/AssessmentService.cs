using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;
using SkillProof.Domain.Scoring;

namespace SkillProof.Application.Features.Assessments;

internal sealed class AssessmentService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles, ITransactionRunner tx,
    IAuditService audit, INotifier notifier, TimeProvider clock) : IAssessmentService
{
    /// <summary>Дополнительное время кандидату после запроса доработки.</summary>
    public const int RevisionGraceDays = 3;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool IsAdmin => currentUser.IsInRole(Roles.Admin);
    private bool IsStaff => IsAdmin || currentUser.IsInRole(Roles.Evaluator);

    public async Task<AssessmentDto> StartReviewAsync(Guid submissionId, CancellationToken ct)
    {
        if (!IsStaff) throw new ForbiddenException();
        var userId = currentUser.RequiredUserId();
        var submission = await db.Submissions.Include(s => s.Assignment)
                             .FirstOrDefaultAsync(s => s.Id == submissionId, ct) ?? throw new NotFoundException("Submission", submissionId);
        if (submission.Status != SubmissionStatus.Submitted)
            throw new BusinessRuleException("Only submitted work that is not yet under review can be taken for review.");

        var assessment = new Assessment { SubmissionId = submissionId, EvaluatorId = userId, Status = AssessmentStatus.Draft };
        db.Assessments.Add(assessment);
        submission.Status = SubmissionStatus.UnderReview;
        submission.Assignment.Status = AssignmentStatus.UnderReview;
        audit.Log("assessment.started", nameof(Assessment), assessment.Id, $"submission={submissionId}");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("This submission has already been taken for review."); }
        return await LoadDtoAsync(assessment.Id, ct);
    }

    public async Task<AssessmentDto> SaveScoresAsync(Guid id, SaveScoresRequest r, CancellationToken ct)
    {
        var a = await GetEditableAsync(id, ct);
        var criteria = await db.AssessmentCriteria.Where(c => c.TaskId == a.Submission.Assignment.TaskId).ToDictionaryAsync(c => c.Id, ct);

        foreach (var input in r.Scores)
        {
            if (!criteria.TryGetValue(input.CriterionId, out var criterion))
                throw new ValidationFailedException("Scores", $"Criterion {input.CriterionId} does not belong to this task.");
            if (input.Score > criterion.MaxScore)
                throw new ValidationFailedException("Scores", $"Score for '{criterion.Name}' must not exceed {criterion.MaxScore}.");

            var existing = a.Scores.FirstOrDefault(s => s.CriterionId == input.CriterionId);
            if (existing is null)
            {
                db.AssessmentScores.Add(new AssessmentScore
                {
                    Assessment = a, CriterionId = criterion.Id, CriterionName = criterion.Name,
                    MaxScore = criterion.MaxScore, Score = Math.Round(input.Score, 2), Comment = input.Comment?.Trim()
                });
            }
            else
            {
                existing.Score = Math.Round(input.Score, 2);
                existing.Comment = input.Comment?.Trim();
            }
        }
        a.Comment = r.Comment?.Trim() ?? a.Comment;
        audit.Log("assessment.scores_saved", nameof(Assessment), id);
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<AssessmentDto> CompleteAsync(Guid id, CompleteAssessmentRequest r, CancellationToken ct)
    {
        var a = await GetEditableAsync(id, ct);
        var assignment = a.Submission.Assignment;
        var task = await db.PracticalTasks.Include(t => t.Criteria).Include(t => t.Skills)
                       .FirstAsync(t => t.Id == assignment.TaskId, ct);

        var missing = task.Criteria.Where(c => a.Scores.All(s => s.CriterionId != c.Id)).Select(c => c.Name).ToList();
        if (missing.Count > 0)
            throw new BusinessRuleException($"All criteria must be scored before completing. Missing: {string.Join(", ", missing)}.");

        var results = task.Criteria.Select(c =>
            new CriterionResult(c.Id, c.SkillId, c.MaxScore, a.Scores.First(s => s.CriterionId == c.Id).Score)).ToList();
        var calc = ScoringPolicy.Calculate(results, task.Skills.Select(s => s.SkillId));

        var profileId = assignment.CandidateProfileId;
        var candidateUserId = await db.CandidateProfiles.Where(p => p.Id == profileId).Select(p => p.UserId).FirstAsync(ct);

        await tx.ExecuteAsync(async token =>
        {
            a.TotalScore = calc.TotalScore;
            a.MaxScore = calc.MaxScore;
            a.Percent = calc.Percent;
            a.Comment = r.Comment?.Trim() ?? a.Comment;
            a.Status = AssessmentStatus.Completed;
            a.CompletedAt = Now;
            a.Submission.Status = SubmissionStatus.Assessed;
            assignment.Status = AssignmentStatus.Completed;
            assignment.CompletedAt = Now;

            foreach (var (skillId, percent) in calc.SkillPercents)
                db.AssessmentSkillScores.Add(new AssessmentSkillScore
                {
                    AssessmentId = a.Id, SkillId = skillId, Percent = percent, TaskDifficulty = task.Difficulty
                });
            await db.SaveChangesAsync(token);

            await UpdateCandidateSkillsAsync(profileId, candidateUserId, a.Id, calc.SkillPercents, task.Difficulty, token);

            notifier.Notify(candidateUserId, NotificationType.AssessmentCompleted, "Task assessed",
                $"Your submission for '{task.Title}' scored {calc.Percent:0.##}%.", a.Id);
            audit.Log("assessment.completed", nameof(Assessment), a.Id, $"percent={calc.Percent}");
            await db.SaveChangesAsync(token);
        }, ct);

        return await LoadDtoAsync(id, ct);
    }

    public async Task<AssessmentDto> RequestRevisionAsync(Guid id, RequestRevisionRequest r, CancellationToken ct)
    {
        var a = await GetEditableAsync(id, ct);
        var assignment = a.Submission.Assignment;
        var title = await db.PracticalTasks.Where(t => t.Id == assignment.TaskId).Select(t => t.Title).FirstAsync(ct);
        var candidateUserId = await db.CandidateProfiles.Where(p => p.Id == assignment.CandidateProfileId).Select(p => p.UserId).FirstAsync(ct);

        a.Status = AssessmentStatus.RevisionRequested;
        a.Comment = r.Comment.Trim();
        a.CompletedAt = Now;
        a.Submission.Status = SubmissionStatus.RevisionRequested;
        assignment.Status = AssignmentStatus.RevisionRequested;
        var minDue = Now.AddDays(RevisionGraceDays);
        if (assignment.DueAt < minDue) assignment.DueAt = minDue;

        notifier.Notify(candidateUserId, NotificationType.RevisionRequested, "Revision requested",
            $"The reviewer asked you to revise your solution for '{title}'.", a.Id);
        audit.Log("assessment.revision_requested", nameof(Assessment), id);
        await db.SaveChangesAsync(ct);
        return await LoadDtoAsync(id, ct);
    }

    public async Task<AssessmentDto> GetAsync(Guid id, CancellationToken ct)
    {
        var a = await db.Assessments.AsNoTracking().Include(x => x.Submission).ThenInclude(s => s.Assignment).ThenInclude(x => x.CandidateProfile)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Assessment", id);

        if (IsStaff)
        {
            // Черновик оценки видит только его автор и администратор.
            if (a.Status == AssessmentStatus.Draft && !IsAdmin && a.EvaluatorId != currentUser.UserId)
                throw new ForbiddenException();
        }
        else
        {
            if (a.Submission.Assignment.CandidateProfile.UserId != currentUser.UserId) throw new ForbiddenException();
            if (a.Status == AssessmentStatus.Draft) throw new NotFoundException("Assessment", id);
        }
        return await LoadDtoAsync(id, ct);
    }

    public async Task<PagedResult<AssessmentSummaryDto>> GetMineAsync(AssessmentSearchQuery q, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var query = db.Assessments.AsNoTracking()
            .Where(a => a.Submission.Assignment.CandidateProfileId == profileId && a.Status != AssessmentStatus.Draft);
        return await Summaries(query, q).ToPagedAsync(q, ct);
    }

    public async Task<PagedResult<AssessmentSummaryDto>> GetEvaluatedAsync(AssessmentSearchQuery q, CancellationToken ct)
    {
        if (!IsStaff) throw new ForbiddenException();
        var userId = currentUser.RequiredUserId();
        var query = db.Assessments.AsNoTracking().AsQueryable();
        if (!IsAdmin) query = query.Where(a => a.EvaluatorId == userId);
        return await Summaries(query, q).ToPagedAsync(q, ct);
    }

    // ---- helpers ----

    private static IQueryable<AssessmentSummaryDto> Summaries(IQueryable<Assessment> query, AssessmentSearchQuery q)
    {
        if (q.Status.HasValue) query = query.Where(a => a.Status == q.Status);
        if (q.TaskId.HasValue) query = query.Where(a => a.Submission.Assignment.TaskId == q.TaskId);
        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("percent", true) => query.OrderByDescending(a => a.Percent),
            ("percent", false) => query.OrderBy(a => a.Percent),
            (_, false) when q.SortBy is not null => query.OrderBy(a => a.CreatedAt),
            _ => query.OrderByDescending(a => a.CreatedAt)
        };
        return query.Select(a => new AssessmentSummaryDto(
            a.Id, a.SubmissionId, a.Submission.Assignment.TaskId, a.Submission.Assignment.Task.Title,
            a.Submission.Assignment.Task.Difficulty, a.Status, a.TotalScore, a.MaxScore, a.Percent, a.Comment, a.CompletedAt,
            a.Submission.Assignment.CandidateProfileId,
            a.Submission.Assignment.CandidateProfile.User.FirstName + " " + a.Submission.Assignment.CandidateProfile.User.LastName));
    }

    /// <summary>Resource-based authorization: менять черновик оценки может только назначенный проверяющий (или Admin).</summary>
    private async Task<Assessment> GetEditableAsync(Guid id, CancellationToken ct)
    {
        if (!IsStaff) throw new ForbiddenException();
        var a = await db.Assessments.Include(x => x.Scores)
                    .Include(x => x.Submission).ThenInclude(s => s.Assignment)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Assessment", id);
        if (!IsAdmin && a.EvaluatorId != currentUser.UserId)
            throw new ForbiddenException("This review is assigned to another evaluator.");
        if (a.Status != AssessmentStatus.Draft)
            throw new BusinessRuleException("The assessment is already finished and cannot be changed.");
        return a;
    }

    /// <summary>
    /// Пересчитывает подтверждённые навыки кандидата по ВСЕМ завершённым проверкам (включая текущую)
    /// и обновляет агрегаты профиля. Подтверждение возможно только через завершённую проверку.
    /// </summary>
    private async Task UpdateCandidateSkillsAsync(
        Guid profileId, Guid candidateUserId, Guid currentAssessmentId,
        IReadOnlyDictionary<Guid, double> skillPercents, TaskDifficulty difficulty, CancellationToken ct)
    {
        foreach (var skillId in skillPercents.Keys)
        {
            var history = await db.AssessmentSkillScores
                .Where(x => x.SkillId == skillId
                            && x.Assessment.Status == AssessmentStatus.Completed
                            && x.Assessment.Submission.Assignment.CandidateProfileId == profileId)
                .Select(x => new SkillTaskResult(x.Percent, x.TaskDifficulty)).ToListAsync(ct);
            // Текущая оценка уже сохранена в БД внутри транзакции и входит в history.
            var aggregate = ScoringPolicy.Aggregate(history);

            var candidateSkill = await db.CandidateSkills
                .FirstOrDefaultAsync(c => c.CandidateProfileId == profileId && c.SkillId == skillId, ct);
            if (candidateSkill is null)
            {
                candidateSkill = new CandidateSkill { CandidateProfileId = profileId, SkillId = skillId };
                db.CandidateSkills.Add(candidateSkill);
            }

            var previous = candidateSkill.VerifiedLevel;
            candidateSkill.VerifiedScore = aggregate.Score;
            candidateSkill.VerifiedTasksCount = aggregate.TasksCount;
            candidateSkill.VerifiedLevel = aggregate.Level;
            if (aggregate.Level.HasValue && aggregate.Level != previous) candidateSkill.VerifiedAt = Now;

            if (aggregate.Level.HasValue && aggregate.Level != previous)
            {
                var name = await db.Skills.Where(s => s.Id == skillId).Select(s => s.Name).FirstAsync(ct);
                notifier.Notify(candidateUserId, NotificationType.SkillVerified, "Skill verified",
                    $"Skill '{name}' is now verified at level {aggregate.Level}.", currentAssessmentId);
            }
        }
        await db.SaveChangesAsync(ct);

        var verified = await db.CandidateSkills
            .Where(c => c.CandidateProfileId == profileId && c.VerifiedLevel != null)
            .Select(c => c.VerifiedScore ?? 0).ToListAsync(ct);
        var profile = await db.CandidateProfiles.FirstAsync(p => p.Id == profileId, ct);
        profile.VerifiedSkillsCount = verified.Count;
        profile.VerifiedScore = ScoringPolicy.ProfileScore(verified);
    }

    private async Task<AssessmentDto> LoadDtoAsync(Guid id, CancellationToken ct)
    {
        var a = await db.Assessments.AsNoTracking()
                    .Include(x => x.Evaluator).Include(x => x.Scores).Include(x => x.SkillScores).ThenInclude(s => s.Skill)
                    .Include(x => x.Submission).ThenInclude(s => s.Assignment).ThenInclude(x => x.Task).ThenInclude(t => t.Criteria)
                    .FirstAsync(x => x.Id == id, ct);
        var task = a.Submission.Assignment.Task;

        // Для завершённых оценок берём снимок; для черновика показываем все критерии (непроставленные — null).
        var scores = a.Status == AssessmentStatus.Draft
            ? task.Criteria.OrderBy(c => c.Order).Select(c =>
            {
                var s = a.Scores.FirstOrDefault(x => x.CriterionId == c.Id);
                return new AssessmentScoreDto(c.Id, c.Name, c.Description, c.MaxScore, s?.Score, s?.Comment);
            }).ToList()
            : a.Scores.OrderBy(s => task.Criteria.FirstOrDefault(c => c.Id == s.CriterionId)?.Order ?? int.MaxValue)
                .Select(s => new AssessmentScoreDto(s.CriterionId, s.CriterionName,
                    task.Criteria.FirstOrDefault(c => c.Id == s.CriterionId)?.Description, s.MaxScore, s.Score, s.Comment)).ToList();

        var draftMax = task.Criteria.Sum(c => (double)c.MaxScore);
        return new AssessmentDto(
            a.Id, a.SubmissionId, a.Submission.AssignmentId, task.Id, task.Title, a.Submission.Version,
            a.EvaluatorId, a.Evaluator.FullName, a.Status,
            a.Status == AssessmentStatus.Draft ? a.Scores.Sum(s => s.Score) : a.TotalScore,
            a.Status == AssessmentStatus.Draft ? draftMax : a.MaxScore,
            a.Percent, a.Comment, a.CreatedAt, a.CompletedAt, scores,
            a.SkillScores.OrderBy(s => s.Skill.Name).Select(s => new AssessmentSkillScoreDto(s.SkillId, s.Skill.Name, s.Percent)).ToList());
    }
}
