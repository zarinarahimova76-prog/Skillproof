using SkillProof.Domain.Common;
using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Entities;

public class PracticalTask : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public TaskDifficulty Difficulty { get; set; }
    public Guid? ProfessionId { get; set; }
    public Profession? Profession { get; set; }
    public PracticalTaskStatus Status { get; set; } = PracticalTaskStatus.Draft;
    public Guid AuthorId { get; set; }
    public ApplicationUser Author { get; set; } = null!;
    /// <summary>Срок выполнения в днях с момента получения задания.</summary>
    public int DurationDays { get; set; } = 7;
    public DateTime? PublishedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }

    public ICollection<TaskSkill> Skills { get; set; } = new List<TaskSkill>();
    public ICollection<AssessmentCriterion> Criteria { get; set; } = new List<AssessmentCriterion>();
    public ICollection<TaskTranslation> Translations { get; set; } = new List<TaskTranslation>();
}

/// <summary>Перевод задания. Основной текст (русский) хранится в самом задании, оценивание идёт по нему.</summary>
public class TaskTranslation
{
    public Guid TaskId { get; set; }
    public PracticalTask Task { get; set; } = null!;
    /// <summary>Код языка: tg или en.</summary>
    public string Language { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    /// <summary>Критерии в том же порядке, что у задания.</summary>
    public List<CriterionText> Criteria { get; set; } = [];
}

public sealed record CriterionText(string Name, string? Description);

public class TaskSkill
{
    public Guid TaskId { get; set; }
    public PracticalTask Task { get; set; } = null!;
    public Guid SkillId { get; set; }
    public Skill Skill { get; set; } = null!;
}

/// <summary>Критерий оценки задания. Может быть привязан к навыку для расчёта оценки по навыку.</summary>
public class AssessmentCriterion : BaseEntity
{
    public Guid TaskId { get; set; }
    public PracticalTask Task { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int MaxScore { get; set; }
    public int Order { get; set; }
    public Guid? SkillId { get; set; }
    public Skill? Skill { get; set; }
}

public class TaskAssignment : BaseEntity
{
    public Guid TaskId { get; set; }
    public PracticalTask Task { get; set; } = null!;
    public Guid CandidateProfileId { get; set; }
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Assigned;
    public DateTime AssignedAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}

public class Submission : BaseEntity
{
    public Guid AssignmentId { get; set; }
    public TaskAssignment Assignment { get; set; } = null!;
    /// <summary>Номер попытки (1, 2, ...). Каждая попытка сохраняется как отдельная версия.</summary>
    public int Version { get; set; }
    public string? Content { get; set; }
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Draft;
    public DateTime? SubmittedAt { get; set; }
    public ICollection<SubmissionAttachment> Attachments { get; set; } = new List<SubmissionAttachment>();
    public Assessment? Assessment { get; set; }
}

public class SubmissionAttachment : BaseEntity
{
    public Guid SubmissionId { get; set; }
    public Submission Submission { get; set; } = null!;
    public AttachmentType Type { get; set; }
    /// <summary>Для ссылок — URL; для файлов — null.</summary>
    public string? Url { get; set; }
    public string? FileName { get; set; }
    /// <summary>Имя файла в хранилище (генерируется сервером, не содержит пользовательских данных).</summary>
    public string? StoredName { get; set; }
    public string? ContentType { get; set; }
    public long SizeBytes { get; set; }
}
