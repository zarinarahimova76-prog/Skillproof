using Microsoft.AspNetCore.Identity;
using SkillProof.Domain.Common;
using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}

public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() { }
    public ApplicationRole(string name) : base(name) { }
}

public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    /// <summary>SHA-256 хэш токена (сам токен в БД не хранится).</summary>
    public string TokenHash { get; set; } = string.Empty;
    /// <summary>Семейство токенов: при повторном использовании отозванного токена отзывается всё семейство.</summary>
    public Guid FamilyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string? CreatedByIp { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedByIp { get; set; }
    public string? ReasonRevoked { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;
}

public class CandidateProfile : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string? Headline { get; set; }
    public string? Summary { get; set; }
    public Guid? ProfessionId { get; set; }
    public Profession? Profession { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public EducationLevel EducationLevel { get; set; }
    public int ExperienceYears { get; set; }
    public int? ExpectedSalary { get; set; }
    public string? SalaryCurrency { get; set; }
    public bool OpenToWork { get; set; } = true;
    public ProfileVisibility Visibility { get; set; } = ProfileVisibility.Private;
    public bool ShowContacts { get; set; }
    public string? Phone { get; set; }
    public string? GitHubUrl { get; set; }
    public string? LinkedInUrl { get; set; }
    /// <summary>Денормализованный средний балл по подтверждённым навыкам (0..100) — для сортировки поиска.</summary>
    public double VerifiedScore { get; set; }
    public int VerifiedSkillsCount { get; set; }

    public ICollection<CandidateSkill> Skills { get; set; } = new List<CandidateSkill>();
    public ICollection<CandidateExperience> Experiences { get; set; } = new List<CandidateExperience>();
    public ICollection<CandidateEducation> Educations { get; set; } = new List<CandidateEducation>();
}

public class CandidateExperience : BaseEntity
{
    public Guid CandidateProfileId { get; set; }
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public string CompanyName { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Description { get; set; }
}

public class CandidateEducation : BaseEntity
{
    public Guid CandidateProfileId { get; set; }
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public string Institution { get; set; } = string.Empty;
    public EducationLevel Level { get; set; }
    public string? FieldOfStudy { get; set; }
    public int StartYear { get; set; }
    public int? EndYear { get; set; }
}

public class EmployerProfile : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string? PositionTitle { get; set; }
    public string? Phone { get; set; }
}

public class Company : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Website { get; set; }
    public string? Industry { get; set; }
    public string? Location { get; set; }
    public int? EmployeesCount { get; set; }
    public bool IsVerified { get; set; }
    public Guid CreatedByUserId { get; set; }
    public ApplicationUser CreatedBy { get; set; } = null!;
    public ICollection<CompanyMember> Members { get; set; } = new List<CompanyMember>();
}

public class CompanyMember : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public CompanyMemberRole Role { get; set; }
}
