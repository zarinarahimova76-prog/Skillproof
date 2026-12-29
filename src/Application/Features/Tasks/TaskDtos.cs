using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Tasks;

public sealed record CriterionDto(Guid Id, string Name, string? Description, int MaxScore, int Order, Guid? SkillId, string? SkillName);
public sealed record TaskSkillDto(Guid SkillId, string Name);

/// <summary>Название задания на другом языке (tg, en).</summary>
public sealed record LocalizedTitleDto(string Language, string Title);
public sealed record CriterionTranslationDto(string Name, string? Description);
/// <summary>Перевод задания. Критерии идут в том же порядке, что и в задании.</summary>
public sealed record TaskTranslationDto(
    string Language, string Title, string Description, string? Instructions, IReadOnlyList<CriterionTranslationDto> Criteria);

public sealed record PracticalTaskDto(
    Guid Id, string Title, string Description, string? Instructions, TaskDifficulty Difficulty,
    Guid? ProfessionId, string? ProfessionName, PracticalTaskStatus Status,
    Guid AuthorId, string AuthorName, int DurationDays, DateTime? PublishedAt, DateTime CreatedAt,
    int TotalMaxScore, IReadOnlyList<TaskSkillDto> Skills, IReadOnlyList<CriterionDto> Criteria,
    IReadOnlyList<TaskTranslationDto> Translations);

public sealed record TaskListItemDto(
    Guid Id, string Title, TaskDifficulty Difficulty, string? ProfessionName, PracticalTaskStatus Status,
    int DurationDays, IReadOnlyList<string> SkillNames, DateTime CreatedAt, DateTime? PublishedAt,
    IReadOnlyList<LocalizedTitleDto> Titles);

public sealed record CriterionRequest(string Name, string? Description, int MaxScore, Guid? SkillId);

public sealed record PracticalTaskRequest(
    string Title, string Description, string? Instructions, TaskDifficulty Difficulty,
    Guid? ProfessionId, int DurationDays, IReadOnlyList<Guid> SkillIds, IReadOnlyList<CriterionRequest> Criteria);

/// <summary>Правка текста опубликованного задания (структура оценивания не меняется).</summary>
public sealed record UpdateTaskContentRequest(string Title, string Description, string? Instructions);

public sealed record TaskSearchQuery : PagedQuery
{
    public string? Search { get; init; }
    public TaskDifficulty? Difficulty { get; init; }
    public Guid? ProfessionId { get; init; }
    public Guid? SkillId { get; init; }
    /// <summary>Только для Evaluator/Admin. Кандидатам всегда возвращаются опубликованные задания.</summary>
    public PracticalTaskStatus? Status { get; init; }
    /// <summary>Только свои задания (для Evaluator).</summary>
    public bool MineOnly { get; init; }
}

public sealed class PracticalTaskRequestValidator : AbstractValidator<PracticalTaskRequest>
{
    public PracticalTaskRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(8000);
        RuleFor(x => x.Instructions).MaximumLength(8000);
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.DurationDays).InclusiveBetween(1, 90);
        RuleFor(x => x.SkillIds).NotNull().Must(s => s.Count <= 10).WithMessage("At most 10 skills per task.")
            .Must(s => s.Distinct().Count() == s.Count).WithMessage("Duplicate skills are not allowed.");
        RuleFor(x => x.Criteria).NotNull().Must(c => c.Count <= 20).WithMessage("At most 20 criteria per task.");
        RuleForEach(x => x.Criteria).SetValidator(new CriterionRequestValidator());
    }
}

public sealed class CriterionRequestValidator : AbstractValidator<CriterionRequest>
{
    public CriterionRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.MaxScore).InclusiveBetween(1, 100);
    }
}

public sealed class UpdateTaskContentRequestValidator : AbstractValidator<UpdateTaskContentRequest>
{
    public UpdateTaskContentRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(8000);
        RuleFor(x => x.Instructions).MaximumLength(8000);
    }
}

public interface IPracticalTaskService
{
    Task<PagedResult<TaskListItemDto>> SearchAsync(TaskSearchQuery query, CancellationToken ct);
    Task<PracticalTaskDto> GetAsync(Guid id, CancellationToken ct);
    Task<PracticalTaskDto> CreateAsync(PracticalTaskRequest request, CancellationToken ct);
    Task<PracticalTaskDto> UpdateAsync(Guid id, PracticalTaskRequest request, CancellationToken ct);
    Task<PracticalTaskDto> UpdateContentAsync(Guid id, UpdateTaskContentRequest request, CancellationToken ct);
    Task<PracticalTaskDto> PublishAsync(Guid id, CancellationToken ct);
    Task<PracticalTaskDto> ArchiveAsync(Guid id, CancellationToken ct);
}
