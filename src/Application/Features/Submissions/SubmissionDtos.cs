using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Common.Validation;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Submissions;

public sealed record AttachmentDto(Guid Id, AttachmentType Type, string? Url, string? FileName, string? ContentType, long SizeBytes);

public sealed record SubmissionDto(
    Guid Id, Guid AssignmentId, Guid TaskId, string TaskTitle, int Version, string? Content, SubmissionStatus Status,
    DateTime CreatedAt, DateTime? SubmittedAt, IReadOnlyList<AttachmentDto> Attachments,
    Guid? AssessmentId, double? AssessmentPercent, string? ReviewerComment);

public sealed record SubmissionContentRequest(string? Content);
public sealed record AddLinkRequest(string Url, string? Title);

public sealed record FileDownload(Stream Content, string FileName, string ContentType);

public sealed class SubmissionContentRequestValidator : AbstractValidator<SubmissionContentRequest>
{
    public SubmissionContentRequestValidator() => RuleFor(x => x.Content).MaximumLength(20000);
}

public sealed class AddLinkRequestValidator : AbstractValidator<AddLinkRequest>
{
    public AddLinkRequestValidator()
    {
        RuleFor(x => x.Url).NotEmpty().MaximumLength(1000)
            .Must(ValidationExtensions.IsHttpUrl).WithMessage("'Url' must be a valid http(s) URL.");
        RuleFor(x => x.Title).MaximumLength(200);
    }
}

public sealed record ReviewQueueQuery : PagedQuery
{
    /// <summary>По умолчанию — ожидающие проверки (Submitted).</summary>
    public SubmissionStatus? Status { get; init; }
    public Guid? TaskId { get; init; }
}

public sealed record ReviewQueueItemDto(
    Guid SubmissionId, Guid AssignmentId, Guid TaskId, string TaskTitle, TaskDifficulty Difficulty,
    Guid CandidateProfileId, string CandidateName, int Version, SubmissionStatus Status, DateTime? SubmittedAt,
    Guid? AssessmentId, string? EvaluatorName);

public interface ISubmissionService
{
    Task<SubmissionDto> CreateDraftAsync(Guid assignmentId, SubmissionContentRequest request, CancellationToken ct);
    Task<SubmissionDto> UpdateDraftAsync(Guid submissionId, SubmissionContentRequest request, CancellationToken ct);
    Task<SubmissionDto> AddLinkAsync(Guid submissionId, AddLinkRequest request, CancellationToken ct);
    Task<SubmissionDto> AddFileAsync(Guid submissionId, Stream content, string fileName, string contentType, CancellationToken ct);
    Task<SubmissionDto> RemoveAttachmentAsync(Guid submissionId, Guid attachmentId, CancellationToken ct);
    Task<SubmissionDto> SubmitAsync(Guid submissionId, CancellationToken ct);
    Task<SubmissionDto> GetAsync(Guid submissionId, CancellationToken ct);
    Task<IReadOnlyList<SubmissionDto>> GetForAssignmentAsync(Guid assignmentId, CancellationToken ct);
    Task<FileDownload> DownloadAsync(Guid submissionId, Guid attachmentId, CancellationToken ct);
    Task<PagedResult<ReviewQueueItemDto>> GetReviewQueueAsync(ReviewQueueQuery query, CancellationToken ct);
}
