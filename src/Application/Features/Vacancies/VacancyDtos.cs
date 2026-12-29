using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Common.Validation;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Vacancies;

public sealed record VacancySkillDto(Guid SkillId, string Name, bool IsRequired, SkillLevel? MinLevel);
public sealed record VacancySkillRequest(Guid SkillId, bool IsRequired, SkillLevel? MinLevel);

public sealed record VacancyDto(
    Guid Id, Guid CompanyId, string CompanyName, bool CompanyVerified, string Title, string Description, string? Requirements,
    Guid? ProfessionId, string? ProfessionName, SeniorityLevel Seniority, WorkFormat WorkFormat, EmploymentType EmploymentType,
    string? Location, int? SalaryMin, int? SalaryMax, string? SalaryCurrency, VacancyStatus Status,
    DateTime CreatedAt, DateTime? PublishedAt, DateTime? ClosedAt,
    IReadOnlyList<VacancySkillDto> Skills, int? ApplicationsCount, string? SourceName, string? SourceUrl);

public sealed record VacancyListItemDto(
    Guid Id, Guid CompanyId, string CompanyName, string Title, SeniorityLevel Seniority, WorkFormat WorkFormat,
    EmploymentType EmploymentType, string? Location, int? SalaryMin, int? SalaryMax, string? SalaryCurrency,
    VacancyStatus Status, DateTime? PublishedAt, IReadOnlyList<string> SkillNames, int? ApplicationsCount, string? SourceName);

/// <summary>Изменяемые поля вакансии (статус, даты и автор здесь отсутствуют — защита от mass assignment).</summary>
public class VacancyRequest
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public Guid? ProfessionId { get; init; }
    public SeniorityLevel Seniority { get; init; }
    public WorkFormat WorkFormat { get; init; }
    public EmploymentType EmploymentType { get; init; }
    public string? Location { get; init; }
    public int? SalaryMin { get; init; }
    public int? SalaryMax { get; init; }
    public string? SalaryCurrency { get; init; }
    public IReadOnlyList<VacancySkillRequest> Skills { get; init; } = [];
}

public sealed class CreateVacancyRequest : VacancyRequest
{
    public Guid CompanyId { get; init; }
}

public sealed record VacancySearchQuery : PagedQuery
{
    public string? Search { get; init; }
    public Guid? ProfessionId { get; init; }
    public IReadOnlyList<Guid>? SkillIds { get; init; }
    public SeniorityLevel? Seniority { get; init; }
    public WorkFormat? WorkFormat { get; init; }
    public EmploymentType? EmploymentType { get; init; }
    public string? Location { get; init; }
    public int? SalaryFrom { get; init; }
    public Guid? CompanyId { get; init; }
}

public sealed record MyVacancyQuery : PagedQuery
{
    public VacancyStatus? Status { get; init; }
    public Guid? CompanyId { get; init; }
    public string? Search { get; init; }
}

public sealed class VacancyRequestValidator : AbstractValidator<VacancyRequest>
{
    public VacancyRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(10000);
        RuleFor(x => x.Requirements).MaximumLength(10000);
        RuleFor(x => x.Seniority).IsInEnum();
        RuleFor(x => x.WorkFormat).IsInEnum();
        RuleFor(x => x.EmploymentType).IsInEnum();
        RuleFor(x => x.Location).MaximumLength(200);
        RuleFor(x => x.SalaryMin).GreaterThanOrEqualTo(0).When(x => x.SalaryMin.HasValue);
        RuleFor(x => x.SalaryMax).GreaterThanOrEqualTo(0).When(x => x.SalaryMax.HasValue);
        RuleFor(x => x.SalaryMax).GreaterThanOrEqualTo(x => x.SalaryMin!.Value)
            .When(x => x.SalaryMin.HasValue && x.SalaryMax.HasValue).WithMessage("Maximum salary must not be less than minimum salary.");
        RuleFor(x => x.SalaryCurrency).OptionalCurrency();
        RuleFor(x => x.SalaryCurrency).NotEmpty().When(x => x.SalaryMin.HasValue || x.SalaryMax.HasValue)
            .WithMessage("Currency is required when a salary range is specified.");
        RuleFor(x => x.Skills).NotNull().Must(s => s.Count <= 30).WithMessage("At most 30 skills.")
            .Must(s => s.Select(i => i.SkillId).Distinct().Count() == s.Count).WithMessage("Duplicate skills are not allowed.");
        RuleForEach(x => x.Skills).ChildRules(s =>
        {
            s.RuleFor(i => i.SkillId).NotEmpty();
            s.RuleFor(i => i.MinLevel).IsInEnum().When(i => i.MinLevel.HasValue);
        });
    }
}

public sealed class CreateVacancyRequestValidator : AbstractValidator<CreateVacancyRequest>
{
    public CreateVacancyRequestValidator()
    {
        Include(new VacancyRequestValidator());
        RuleFor(x => x.CompanyId).NotEmpty();
    }
}

public interface IVacancyService
{
    Task<PagedResult<VacancyListItemDto>> SearchAsync(VacancySearchQuery query, CancellationToken ct);
    Task<PagedResult<VacancyListItemDto>> GetMineAsync(MyVacancyQuery query, CancellationToken ct);
    Task<VacancyDto> GetAsync(Guid id, CancellationToken ct);
    Task<VacancyDto> CreateAsync(CreateVacancyRequest request, CancellationToken ct);
    Task<VacancyDto> UpdateAsync(Guid id, VacancyRequest request, CancellationToken ct);
    Task<VacancyDto> PublishAsync(Guid id, CancellationToken ct);
    Task<VacancyDto> CloseAsync(Guid id, CancellationToken ct);
    Task<VacancyDto> ArchiveAsync(Guid id, CancellationToken ct);
}
