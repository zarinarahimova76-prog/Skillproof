using SkillProof.Domain.Common;
using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Entities;

public class Assessment : BaseEntity
{
    public Guid SubmissionId { get; set; }
    public Submission Submission { get; set; } = null!;
    public Guid EvaluatorId { get; set; }
    public ApplicationUser Evaluator { get; set; } = null!;
    public AssessmentStatus Status { get; set; } = AssessmentStatus.Draft;
    public double TotalScore { get; set; }
    public double MaxScore { get; set; }
    /// <summary>Итоговый балл за задание, 0..100.</summary>
    public double Percent { get; set; }
    public string? Comment { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ICollection<AssessmentScore> Scores { get; set; } = new List<AssessmentScore>();
    public ICollection<AssessmentSkillScore> SkillScores { get; set; } = new List<AssessmentSkillScore>();
}

/// <summary>Оценка по критерию. Название и максимум сохраняются снимком на момент оценки.</summary>
public class AssessmentScore : BaseEntity
{
    public Guid AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;
    public Guid CriterionId { get; set; }
    public AssessmentCriterion Criterion { get; set; } = null!;
    public string CriterionName { get; set; } = string.Empty;
    public int MaxScore { get; set; }
    public double Score { get; set; }
    public string? Comment { get; set; }
}

/// <summary>Результат по навыку, рассчитанный для конкретной проверки (история подтверждения).</summary>
public class AssessmentSkillScore
{
    public Guid AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;
    public Guid SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
    public double Percent { get; set; }
    public TaskDifficulty TaskDifficulty { get; set; }
}
