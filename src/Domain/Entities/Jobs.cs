using SkillProof.Domain.Common;
using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Entities;

public class Vacancy : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public Guid CreatedByUserId { get; set; }
    public ApplicationUser CreatedBy { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Requirements { get; set; }
    public Guid? ProfessionId { get; set; }
    public Profession? Profession { get; set; }
    public SeniorityLevel Seniority { get; set; }
    public WorkFormat WorkFormat { get; set; }
    public EmploymentType EmploymentType { get; set; }
    public string? Location { get; set; }
    public int? SalaryMin { get; set; }
    public int? SalaryMax { get; set; }
    public string? SalaryCurrency { get; set; }
    public VacancyStatus Status { get; set; } = VacancyStatus.Draft;
    public DateTime? PublishedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    /// <summary>Объявление с другого сайта: откликаются по ссылке, а компания на SkillProof не зарегистрирована.</summary>
    public string? SourceUrl { get; set; }
    public string? SourceName { get; set; }
    /// <summary>Работодатель, как он назван в исходном объявлении.</summary>
    public string? EmployerName { get; set; }
    public ICollection<VacancySkill> Skills { get; set; } = new List<VacancySkill>();
    public ICollection<JobApplication> Applications { get; set; } = new List<JobApplication>();
}

public class VacancySkill
{
    public Guid VacancyId { get; set; }
    public Vacancy Vacancy { get; set; } = null!;
    public Guid SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    public bool IsRequired { get; set; } = true;
    public SkillLevel? MinLevel { get; set; }
}

public class JobApplication : BaseEntity
{
    public Guid VacancyId { get; set; }
    public Vacancy Vacancy { get; set; } = null!;
    public Guid CandidateProfileId { get; set; }
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public string? CoverLetter { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
    public DateTime StatusChangedAt { get; set; }
    public string? EmployerNote { get; set; }
}

public class FavoriteCandidate : BaseEntity
{
    public Guid EmployerUserId { get; set; }
    public ApplicationUser EmployerUser { get; set; } = null!;
    public Guid CandidateProfileId { get; set; }
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public string? Note { get; set; }
}

public class Notification : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public Guid? RelatedEntityId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
