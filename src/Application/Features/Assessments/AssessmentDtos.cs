using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Assessments;

public sealed record AssessmentScoreDto(Guid CriterionId, string Name, string? Description, int MaxScore, double? Score, string? Comment);
public sealed record AssessmentSkillScoreDto(Guid SkillId, string SkillName, double Percent);

public sealed record AssessmentDto(
    Guid Id, Guid SubmissionId, Guid AssignmentId, Guid TaskId, string TaskTitle, int SubmissionVersion,
    Guid EvaluatorId, string EvaluatorName, AssessmentStatus Status,
    double TotalScore, double MaxScore, double Percent, string? Comment,
    DateTime CreatedAt, DateTime? CompletedAt,
    IReadOnlyList<AssessmentScoreDto> Scores, IReadOnlyList<AssessmentSkillScoreDto> SkillScores);

public sealed record AssessmentSummaryDto(
    Guid Id, Guid SubmissionId, Guid TaskId, string TaskTitle, TaskDifficulty Difficulty, AssessmentStatus Status,
    double TotalScore, double MaxScore, double Percent, string? Comment, DateTime? CompletedAt,
    Guid CandidateProfileId, string CandidateName);

public sealed record ScoreInput(Guid CriterionId, double Score, string? Comment);
public sealed record SaveScoresRequest(string? Comment, IReadOnlyList<ScoreInput> Scores);
public sealed record CompleteAssessmentRequest(string? Comment);
public sealed record RequestRevisionRequest(string Comment);

public sealed record AssessmentSearchQuery : PagedQuery
{
    public AssessmentStatus? Status { get; init; }
    public Guid? TaskId { get; init; }
}

public sealed class SaveScoresRequestValidator : AbstractValidator<SaveScoresRequest>
{
    public SaveScoresRequestValidator()
    {
        RuleFor(x => x.Comment).MaximumLength(4000);
        RuleFor(x => x.Scores).NotNull().Must(s => s.Count is > 0 and <= 50).WithMessage("Provide between 1 and 50 scores.")
            .Must(s => s.Select(i => i.CriterionId).Distinct().Count() == s.Count).WithMessage("Duplicate criteria are not allowed.");
        RuleForEach(x => x.Scores).ChildRules(s =>
        {
            s.RuleFor(i => i.CriterionId).NotEmpty();
            s.RuleFor(i => i.Score).GreaterThanOrEqualTo(0);
            s.RuleFor(i => i.Comment).MaximumLength(2000);
        });
    }
}

public sealed class CompleteAssessmentRequestValidator : AbstractValidator<CompleteAssessmentRequest>
{
    public CompleteAssessmentRequestValidator() => RuleFor(x => x.Comment).MaximumLength(4000);
}

public sealed class RequestRevisionRequestValidator : AbstractValidator<RequestRevisionRequest>
{
    public RequestRevisionRequestValidator() => RuleFor(x => x.Comment).NotEmpty().MaximumLength(4000);
}

public interface IAssessmentService
{
    Task<AssessmentDto> StartReviewAsync(Guid submissionId, CancellationToken ct);
    Task<AssessmentDto> SaveScoresAsync(Guid assessmentId, SaveScoresRequest request, CancellationToken ct);
    Task<AssessmentDto> CompleteAsync(Guid assessmentId, CompleteAssessmentRequest request, CancellationToken ct);
    Task<AssessmentDto> RequestRevisionAsync(Guid assessmentId, RequestRevisionRequest request, CancellationToken ct);
    Task<AssessmentDto> GetAsync(Guid assessmentId, CancellationToken ct);
    Task<PagedResult<AssessmentSummaryDto>> GetMineAsync(AssessmentSearchQuery query, CancellationToken ct);
    Task<PagedResult<AssessmentSummaryDto>> GetEvaluatedAsync(AssessmentSearchQuery query, CancellationToken ct);
}
