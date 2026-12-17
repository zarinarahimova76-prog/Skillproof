namespace SkillProof.Domain.Enums;

public enum ProfileVisibility { Private = 0, EmployersOnly = 1, Public = 2 }

public enum EducationLevel { None = 0, Secondary = 1, Vocational = 2, Bachelor = 3, Master = 4, Doctorate = 5 }

public enum CompanyMemberRole { Recruiter = 0, Manager = 1, Owner = 2 }

/// <summary>Сложность задания. Числовое значение используется как вес и как потолок уровня навыка.</summary>
public enum TaskDifficulty { Easy = 1, Medium = 2, Hard = 3, Expert = 4 }

public enum PracticalTaskStatus { Draft = 0, Published = 1, Archived = 2 }

public enum AssignmentStatus
{
    Assigned = 0,
    InProgress = 1,
    Submitted = 2,
    UnderReview = 3,
    RevisionRequested = 4,
    Completed = 5,
    Expired = 6,
    Cancelled = 7
}

public enum SubmissionStatus { Draft = 0, Submitted = 1, UnderReview = 2, RevisionRequested = 3, Assessed = 4 }

public enum AttachmentType { File = 0, Link = 1 }

public enum AssessmentStatus { Draft = 0, Completed = 1, RevisionRequested = 2 }

/// <summary>Подтверждённый уровень навыка (1..4).</summary>
public enum SkillLevel { Beginner = 1, Intermediate = 2, Advanced = 3, Expert = 4 }

public enum SeniorityLevel { Intern = 0, Junior = 1, Middle = 2, Senior = 3, Lead = 4 }

public enum WorkFormat { Office = 0, Remote = 1, Hybrid = 2 }

public enum EmploymentType { FullTime = 0, PartTime = 1, Contract = 2, Internship = 3 }

public enum VacancyStatus { Draft = 0, Published = 1, Closed = 2, Archived = 3 }

public enum ApplicationStatus { Pending = 0, Reviewing = 1, Shortlisted = 2, Interview = 3, Accepted = 4, Rejected = 5, Withdrawn = 6 }

public enum NotificationType
{
    AssessmentCompleted = 0,
    RevisionRequested = 1,
    SkillVerified = 2,
    ApplicationReceived = 3,
    ApplicationStatusChanged = 4,
    ApplicationWithdrawn = 5,
    SubmissionReceived = 6,
    System = 7
}
