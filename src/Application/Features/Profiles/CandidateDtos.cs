using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Profiles;

public sealed record ExperienceDto(Guid Id, string CompanyName, string Position, DateOnly StartDate, DateOnly? EndDate, string? Description);
public sealed record EducationDto(Guid Id, string Institution, EducationLevel Level, string? FieldOfStudy, int StartYear, int? EndYear);

public sealed record CandidateSkillDto(
    Guid SkillId, string SkillName, string CategoryName,
    SkillLevel? DeclaredLevel, int? YearsOfExperience,
    bool IsVerified, SkillLevel? VerifiedLevel, double? VerifiedScore, int VerifiedTasksCount, DateTime? VerifiedAt);

public sealed record CandidateProfileDto(
    Guid Id, Guid UserId, string FirstName, string LastName, string Email,
    string? Headline, string? Summary, Guid? ProfessionId, string? ProfessionName,
    string? Country, string? City, EducationLevel EducationLevel, int ExperienceYears,
    int? ExpectedSalary, string? SalaryCurrency, bool OpenToWork,
    ProfileVisibility Visibility, bool ShowContacts, string? Phone, string? GitHubUrl, string? LinkedInUrl,
    double VerifiedScore, int VerifiedSkillsCount,
    IReadOnlyList<ExperienceDto> Experiences, IReadOnlyList<EducationDto> Educations, IReadOnlyList<CandidateSkillDto> Skills);

/// <summary>Явный список изменяемых полей (защита от mass assignment): Visibility и баллы здесь отсутствуют.</summary>
public sealed record UpdateCandidateProfileRequest(
    string FirstName, string LastName, string? Headline, string? Summary, Guid? ProfessionId,
    string? Country, string? City, EducationLevel EducationLevel, int ExperienceYears,
    int? ExpectedSalary, string? SalaryCurrency, bool OpenToWork,
    string? Phone, string? GitHubUrl, string? LinkedInUrl);

public sealed record UpdateVisibilityRequest(ProfileVisibility Visibility, bool ShowContacts);

public sealed record ExperienceRequest(string CompanyName, string Position, DateOnly StartDate, DateOnly? EndDate, string? Description);
public sealed record EducationRequest(string Institution, EducationLevel Level, string? FieldOfStudy, int StartYear, int? EndYear);

public sealed record AddCandidateSkillRequest(Guid SkillId, SkillLevel? DeclaredLevel, int? YearsOfExperience);
public sealed record UpdateCandidateSkillRequest(SkillLevel? DeclaredLevel, int? YearsOfExperience);

public sealed record EmployerCompanyDto(Guid CompanyId, string CompanyName, CompanyMemberRole Role);
public sealed record EmployerProfileDto(
    Guid Id, Guid UserId, string FirstName, string LastName, string Email,
    string? PositionTitle, string? Phone, IReadOnlyList<EmployerCompanyDto> Companies);
public sealed record UpdateEmployerProfileRequest(string FirstName, string LastName, string? PositionTitle, string? Phone);
