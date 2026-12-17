using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Common.Validation;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Companies;

public sealed record CompanyDto(
    Guid Id, string Name, string? Description, string? Website, string? Industry, string? Location,
    int? EmployeesCount, bool IsVerified, DateTime CreatedAt);

public sealed record CompanyMemberDto(Guid UserId, string FullName, string Email, CompanyMemberRole Role);

public sealed record CompanyRequest(string Name, string? Description, string? Website, string? Industry, string? Location, int? EmployeesCount);
public sealed record AddCompanyMemberRequest(string Email, CompanyMemberRole Role);
public sealed record SetCompanyVerifiedRequest(bool IsVerified);

public sealed record CompanySearchQuery : PagedQuery
{
    public string? Search { get; init; }
}

public sealed class CompanyRequestValidator : AbstractValidator<CompanyRequest>
{
    public CompanyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.Website).OptionalHttpUrl();
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.Location).MaximumLength(200);
        RuleFor(x => x.EmployeesCount).GreaterThan(0).When(x => x.EmployeesCount.HasValue);
    }
}

public sealed class AddCompanyMemberRequestValidator : AbstractValidator<AddCompanyMemberRequest>
{
    public AddCompanyMemberRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Role).IsInEnum().NotEqual(CompanyMemberRole.Owner)
            .WithMessage("Owner role cannot be assigned.");
    }
}

public interface ICompanyService
{
    Task<CompanyDto> CreateAsync(CompanyRequest request, CancellationToken ct);
    Task<CompanyDto> GetAsync(Guid id, CancellationToken ct);
    Task<PagedResult<CompanyDto>> SearchAsync(CompanySearchQuery query, CancellationToken ct);
    Task<IReadOnlyList<CompanyDto>> GetMineAsync(CancellationToken ct);
    Task<CompanyDto> UpdateAsync(Guid id, CompanyRequest request, CancellationToken ct);
    Task<IReadOnlyList<CompanyMemberDto>> GetMembersAsync(Guid id, CancellationToken ct);
    Task<CompanyMemberDto> AddMemberAsync(Guid id, AddCompanyMemberRequest request, CancellationToken ct);
    Task RemoveMemberAsync(Guid id, Guid userId, CancellationToken ct);
    Task<CompanyDto> SetVerifiedAsync(Guid id, SetCompanyVerifiedRequest request, CancellationToken ct);
}
