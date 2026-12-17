using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Search;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Applications;

public sealed record ApplyRequest(string? CoverLetter);
public sealed record UpdateApplicationStatusRequest(ApplicationStatus Status, string? Note);

public sealed record ApplicationDto(
    Guid Id, Guid VacancyId, string VacancyTitle, Guid CompanyId, string CompanyName,
    Guid CandidateProfileId, string CandidateName, string? CoverLetter, ApplicationStatus Status,
    DateTime AppliedAt, DateTime StatusChangedAt, string? EmployerNote,
    double CandidateVerifiedScore, int CandidateVerifiedSkillsCount);

public sealed record ApplicationDetailDto(ApplicationDto Application, CandidateDetailDto Candidate);

public sealed record MyApplicationQuery : PagedQuery { public ApplicationStatus? Status { get; init; } }
public sealed record VacancyApplicationQuery : PagedQuery { public ApplicationStatus? Status { get; init; } }

public sealed class ApplyRequestValidator : AbstractValidator<ApplyRequest>
{
    public ApplyRequestValidator() => RuleFor(x => x.CoverLetter).MaximumLength(4000);
}

public sealed class UpdateApplicationStatusRequestValidator : AbstractValidator<UpdateApplicationStatusRequest>
{
    public UpdateApplicationStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum().NotEqual(ApplicationStatus.Withdrawn)
            .WithMessage("Only the candidate can withdraw an application.")
            .NotEqual(ApplicationStatus.Pending).WithMessage("An application cannot be moved back to Pending.");
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

public interface IJobApplicationService
{
    Task<ApplicationDto> ApplyAsync(Guid vacancyId, ApplyRequest request, CancellationToken ct);
    Task<PagedResult<ApplicationDto>> GetMineAsync(MyApplicationQuery query, CancellationToken ct);
    Task<ApplicationDto> WithdrawAsync(Guid applicationId, CancellationToken ct);
    Task<PagedResult<ApplicationDto>> GetForVacancyAsync(Guid vacancyId, VacancyApplicationQuery query, CancellationToken ct);
    Task<ApplicationDetailDto> GetDetailAsync(Guid applicationId, CancellationToken ct);
    Task<ApplicationDto> UpdateStatusAsync(Guid applicationId, UpdateApplicationStatusRequest request, CancellationToken ct);
}
