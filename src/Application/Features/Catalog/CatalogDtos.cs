using FluentValidation;
using SkillProof.Application.Common.Models;

namespace SkillProof.Application.Features.Catalog;

public sealed record SkillCategoryDto(Guid Id, string Name, string? Description, int SkillsCount);
public sealed record SkillCategoryRequest(string Name, string? Description);

public sealed record SkillDto(Guid Id, string Name, string? Description, Guid CategoryId, string CategoryName, bool IsActive);
public sealed record SkillRequest(string Name, string? Description, Guid CategoryId);
public sealed record SkillSearchQuery : PagedQuery
{
    public string? Search { get; init; }
    public Guid? CategoryId { get; init; }
    /// <summary>Только для администратора: включить деактивированные навыки.</summary>
    public bool IncludeInactive { get; init; }
}

public sealed record ProfessionSkillDto(Guid SkillId, string SkillName, bool IsCore);
public sealed record ProfessionDto(Guid Id, string Name, string? Description, bool IsActive, IReadOnlyList<ProfessionSkillDto> Skills);
public sealed record ProfessionRequest(string Name, string? Description);
public sealed record ProfessionSkillItem(Guid SkillId, bool IsCore);
public sealed record SetProfessionSkillsRequest(IReadOnlyList<ProfessionSkillItem> Skills);

public sealed class SkillCategoryRequestValidator : AbstractValidator<SkillCategoryRequest>
{
    public SkillCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class SkillRequestValidator : AbstractValidator<SkillRequest>
{
    public SkillRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

public sealed class ProfessionRequestValidator : AbstractValidator<ProfessionRequest>
{
    public ProfessionRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

public sealed class SetProfessionSkillsRequestValidator : AbstractValidator<SetProfessionSkillsRequest>
{
    public SetProfessionSkillsRequestValidator()
    {
        RuleFor(x => x.Skills).NotNull().Must(s => s.Count <= 100).WithMessage("At most 100 skills.");
        RuleFor(x => x.Skills).Must(s => s.Select(i => i.SkillId).Distinct().Count() == s.Count)
            .WithMessage("Duplicate skills are not allowed.");
    }
}

public interface ISkillCatalogService
{
    Task<IReadOnlyList<SkillCategoryDto>> GetCategoriesAsync(CancellationToken ct);
    Task<SkillCategoryDto> CreateCategoryAsync(SkillCategoryRequest request, CancellationToken ct);
    Task<SkillCategoryDto> UpdateCategoryAsync(Guid id, SkillCategoryRequest request, CancellationToken ct);
    Task DeleteCategoryAsync(Guid id, CancellationToken ct);

    Task<PagedResult<SkillDto>> SearchSkillsAsync(SkillSearchQuery query, CancellationToken ct);
    Task<SkillDto> GetSkillAsync(Guid id, CancellationToken ct);
    Task<SkillDto> CreateSkillAsync(SkillRequest request, CancellationToken ct);
    Task<SkillDto> UpdateSkillAsync(Guid id, SkillRequest request, CancellationToken ct);
    /// <summary>Удаляет навык; если он уже используется — деактивирует (история подтверждений сохраняется).</summary>
    Task DeleteSkillAsync(Guid id, CancellationToken ct);
}

public interface IProfessionService
{
    Task<IReadOnlyList<ProfessionDto>> GetAllAsync(bool includeInactive, CancellationToken ct);
    Task<ProfessionDto> GetAsync(Guid id, CancellationToken ct);
    Task<ProfessionDto> CreateAsync(ProfessionRequest request, CancellationToken ct);
    Task<ProfessionDto> UpdateAsync(Guid id, ProfessionRequest request, CancellationToken ct);
    Task<ProfessionDto> SetSkillsAsync(Guid id, SetProfessionSkillsRequest request, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
}
