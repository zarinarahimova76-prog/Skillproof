using FluentValidation;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Ai;

public sealed record AiStatusDto(bool Enabled);

public sealed record AiScoreSuggestionDto(Guid CriterionId, string Name, int MaxScore, double Score, string? Comment);

/// <summary>Черновик оценки. Не сохраняется: финальное решение принимает Evaluator.</summary>
public sealed record AiAssessmentDraftDto(Guid AssessmentId, string? Comment, IReadOnlyList<AiScoreSuggestionDto> Scores, string Notice);

/// <summary>Предварительная проверка для кандидата. Не сохраняется и навык не подтверждает.</summary>
public sealed record AiSolutionCheckDto(Guid SubmissionId, double Percent, string? Comment, IReadOnlyList<AiScoreSuggestionDto> Scores, string Notice);

public sealed record AiCandidateMatchDto(Guid CandidateProfileId, string CandidateName, string? Headline, int Rank, int MatchScore, string Reason);

public sealed record AiCandidateMatchResultDto(Guid VacancyId, IReadOnlyList<AiCandidateMatchDto> Matches, int Considered, string Notice);

public sealed record AiGenerateTaskRequest(Guid SkillId, TaskDifficulty Difficulty, string? Topic, Guid? ProfessionId);

public sealed record AiProfileTipDto(string Area, string Tip, string Priority);

public sealed record AiProfileTipsDto(IReadOnlyList<AiProfileTipDto> Tips, string Notice);

public sealed class AiGenerateTaskRequestValidator : AbstractValidator<AiGenerateTaskRequest>
{
    public AiGenerateTaskRequestValidator()
    {
        RuleFor(x => x.SkillId).NotEmpty();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.Topic).MaximumLength(300);
    }
}

public interface IAiAssistantService
{
    bool IsEnabled { get; }
    Task<AiAssessmentDraftDto> SuggestAssessmentAsync(Guid assessmentId, CancellationToken ct);
    Task<AiSolutionCheckDto> CheckSubmissionAsync(Guid submissionId, CancellationToken ct);
    Task<AiCandidateMatchResultDto> MatchCandidatesAsync(Guid vacancyId, CancellationToken ct);
    Task<Tasks.PracticalTaskDto> GenerateTaskAsync(AiGenerateTaskRequest request, CancellationToken ct);
    Task<AiProfileTipsDto> ProfileTipsAsync(CancellationToken ct);
}
