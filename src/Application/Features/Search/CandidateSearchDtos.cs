using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Search;

public sealed record VerifiedSkillBadgeDto(Guid SkillId, string SkillName, SkillLevel Level, double Score);

public sealed record CandidateSearchItemDto(
    Guid ProfileId, string FullName, string? Headline, string? ProfessionName, string? Country, string? City,
    EducationLevel EducationLevel, int ExperienceYears, bool OpenToWork,
    double VerifiedScore, int VerifiedSkillsCount, IReadOnlyList<VerifiedSkillBadgeDto> TopSkills, bool IsFavorite);

public sealed record CandidateContactsDto(string? Email, string? Phone, string? GitHubUrl, string? LinkedInUrl);
public sealed record CandidateSkillView(Guid SkillId, string SkillName, string CategoryName, bool IsVerified, SkillLevel? VerifiedLevel, double? VerifiedScore, SkillLevel? DeclaredLevel, int? YearsOfExperience);
public sealed record CandidateExperienceView(string CompanyName, string Position, DateOnly StartDate, DateOnly? EndDate, string? Description);
public sealed record CandidateEducationView(string Institution, EducationLevel Level, string? FieldOfStudy, int StartYear, int? EndYear);
public sealed record CandidateTaskResultView(string TaskTitle, TaskDifficulty Difficulty, double Percent, DateTime? CompletedAt);

/// <summary>Публичное представление кандидата для работодателя (только разрешённые поля).</summary>
public sealed record CandidateDetailDto(
    Guid ProfileId, string FullName, string? Headline, string? Summary, string? ProfessionName,
    string? Country, string? City, EducationLevel EducationLevel, int ExperienceYears,
    int? ExpectedSalary, string? SalaryCurrency, bool OpenToWork,
    double VerifiedScore, int VerifiedSkillsCount,
    IReadOnlyList<CandidateSkillView> Skills, IReadOnlyList<CandidateExperienceView> Experiences,
    IReadOnlyList<CandidateEducationView> Educations, IReadOnlyList<CandidateTaskResultView> CompletedTasks,
    CandidateContactsDto? Contacts, bool IsFavorite);

public sealed record CandidateSearchQuery : PagedQuery
{
    public string? Search { get; init; }
    public IReadOnlyList<Guid>? SkillIds { get; init; }
    /// <summary>true — кандидат должен владеть ВСЕМИ указанными навыками, false — хотя бы одним.</summary>
    public bool MatchAllSkills { get; init; } = true;
    /// <summary>Учитывать только подтверждённые навыки.</summary>
    public bool VerifiedSkillsOnly { get; init; }
    /// <summary>Минимальный подтверждённый уровень указанных навыков (подразумевает VerifiedSkillsOnly).</summary>
    public SkillLevel? MinSkillLevel { get; init; }
    public Guid? ProfessionId { get; init; }
    public EducationLevel? MinEducationLevel { get; init; }
    public double? MinVerifiedScore { get; init; }
    public int? MinExperienceYears { get; init; }
    public int? MaxExperienceYears { get; init; }
    public string? Country { get; init; }
    public string? City { get; init; }
    public bool? OpenToWork { get; init; }
}

public sealed class CandidateSearchQueryValidator : AbstractValidator<CandidateSearchQuery>
{
    public CandidateSearchQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.SkillIds).Must(s => s is null || s.Count <= 20).WithMessage("At most 20 skills in a filter.");
        RuleFor(x => x.MinVerifiedScore).InclusiveBetween(0, 100).When(x => x.MinVerifiedScore.HasValue);
        RuleFor(x => x.MinExperienceYears).GreaterThanOrEqualTo(0).When(x => x.MinExperienceYears.HasValue);
        RuleFor(x => x.MaxExperienceYears).GreaterThanOrEqualTo(x => x.MinExperienceYears ?? 0).When(x => x.MaxExperienceYears.HasValue);
    }
}

public interface ICandidateSearchService
{
    Task<PagedResult<CandidateSearchItemDto>> SearchAsync(CandidateSearchQuery query, CancellationToken ct);
    Task<CandidateDetailDto> GetAsync(Guid profileId, CancellationToken ct);
}

/// <summary>Формирует представление кандидата для работодателя; используется поиском, избранным и откликами.</summary>
public interface ICandidateViewService
{
    /// <param name="profileId">Профиль кандидата.</param>
    /// <param name="applied">true — кандидат сам откликнулся на вакансию работодателя: профиль и контакты доступны независимо от видимости.</param>
    Task<CandidateDetailDto> GetViewAsync(Guid profileId, bool applied, CancellationToken ct);
}
