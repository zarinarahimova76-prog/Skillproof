using SkillProof.Domain.Common;
using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Entities;

public class SkillCategory : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ICollection<Skill> Skills { get; set; } = new List<Skill>();
}

public class Skill : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public SkillCategory Category { get; set; } = null!;
    public bool IsActive { get; set; } = true;
}

public class Profession : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<ProfessionSkill> Skills { get; set; } = new List<ProfessionSkill>();
}

public class ProfessionSkill
{
    public Guid ProfessionId { get; set; }
    public Profession Profession { get; set; } = null!;
    public Guid SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    public bool IsCore { get; set; }
}

public class CandidateSkill : BaseEntity
{
    public Guid CandidateProfileId { get; set; }
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public Guid SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    /// <summary>Самооценка кандидата (не является подтверждением).</summary>
    public SkillLevel? DeclaredLevel { get; set; }
    public int? YearsOfExperience { get; set; }
    /// <summary>Подтверждённый уровень: заполняется только системой по итогам завершённых проверок.</summary>
    public SkillLevel? VerifiedLevel { get; set; }
    public double? VerifiedScore { get; set; }
    public int VerifiedTasksCount { get; set; }
    public DateTime? VerifiedAt { get; set; }

    public bool IsVerified => VerifiedLevel.HasValue;
}
