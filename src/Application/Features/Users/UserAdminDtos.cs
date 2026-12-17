using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;

namespace SkillProof.Application.Features.Users;

public sealed record UserDto(
    Guid Id, string Email, string FirstName, string LastName, bool IsActive, bool EmailConfirmed,
    IReadOnlyList<string> Roles, DateTime CreatedAt, DateTime? LastLoginAt);

public sealed record UserSearchQuery : PagedQuery
{
    public string? Search { get; init; }
    public string? Role { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record CreateStaffUserRequest(string Email, string Password, string FirstName, string LastName, string Role);
public sealed record SetUserActiveRequest(bool IsActive);

public sealed record AuditLogDto(Guid Id, Guid? UserId, string Action, string EntityType, string? EntityId, string? Details, string? IpAddress, DateTime CreatedAt);
public sealed record AuditLogQuery : PagedQuery
{
    public Guid? UserId { get; init; }
    public string? Action { get; init; }
    public string? EntityType { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
}

public sealed record PlatformStatsDto(
    int Users, int Candidates, int Employers, int Evaluators,
    int PublishedTasks, int PendingReviews, int CompletedAssessments, int VerifiedSkills,
    int PublishedVacancies, int JobApplications, int Companies);

public sealed class CreateStaffUserRequestValidator : AbstractValidator<CreateStaffUserRequest>
{
    public CreateStaffUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128)
            .Matches("[A-Z]").Matches("[a-z]").Matches("[0-9]");
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Role).Must(r => r is Roles.Evaluator or Roles.Admin)
            .WithMessage("Role must be 'Evaluator' or 'Admin'.");
    }
}

public interface IUserAdminService
{
    Task<PagedResult<UserDto>> SearchAsync(UserSearchQuery query, CancellationToken ct);
    Task<UserDto> GetAsync(Guid id, CancellationToken ct);
    Task<UserDto> CreateStaffAsync(CreateStaffUserRequest request, CancellationToken ct);
    Task<UserDto> SetActiveAsync(Guid id, SetUserActiveRequest request, CancellationToken ct);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQuery query, CancellationToken ct);
    Task<PlatformStatsDto> GetStatsAsync(CancellationToken ct);
}
