using Microsoft.EntityFrameworkCore;
using SkillProof.Domain.Entities;

namespace SkillProof.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<ApplicationUser> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>> UserRoles { get; }
    DbSet<ApplicationRole> AppRoles { get; }
    DbSet<CandidateProfile> CandidateProfiles { get; }
    DbSet<CandidateExperience> CandidateExperiences { get; }
    DbSet<CandidateEducation> CandidateEducations { get; }
    DbSet<EmployerProfile> EmployerProfiles { get; }
    DbSet<Company> Companies { get; }
    DbSet<CompanyMember> CompanyMembers { get; }
    DbSet<SkillCategory> SkillCategories { get; }
    DbSet<Skill> Skills { get; }
    DbSet<Profession> Professions { get; }
    DbSet<ProfessionSkill> ProfessionSkills { get; }
    DbSet<CandidateSkill> CandidateSkills { get; }
    DbSet<PracticalTask> PracticalTasks { get; }
    DbSet<TaskSkill> TaskSkills { get; }
    DbSet<TaskTranslation> TaskTranslations { get; }
    DbSet<AssessmentCriterion> AssessmentCriteria { get; }
    DbSet<TaskAssignment> TaskAssignments { get; }
    DbSet<Submission> Submissions { get; }
    DbSet<SubmissionAttachment> SubmissionAttachments { get; }
    DbSet<Assessment> Assessments { get; }
    DbSet<AssessmentScore> AssessmentScores { get; }
    DbSet<AssessmentSkillScore> AssessmentSkillScores { get; }
    DbSet<Vacancy> Vacancies { get; }
    DbSet<VacancySkill> VacancySkills { get; }
    DbSet<JobApplication> JobApplications { get; }
    DbSet<FavoriteCandidate> FavoriteCandidates { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Выполняет набор операций в одной транзакции БД (с поддержкой стратегии повторов провайдера).</summary>
public interface ITransactionRunner
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);
    Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
}

public interface ICurrentUser
{
    Guid? UserId { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    bool IsInRole(string role);
}

public static class CurrentUserExtensions
{
    public static Guid RequiredUserId(this ICurrentUser user) =>
        user.UserId ?? throw new Common.Exceptions.UnauthorizedAppException("User is not authenticated.");
}

public sealed record AccessToken(string Token, DateTime ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(ApplicationUser user, IEnumerable<string> roles);
    /// <summary>Криптостойкий случайный refresh-токен (в открытом виде отдаётся клиенту, в БД хранится хэш).</summary>
    string GenerateRefreshToken();
}

/// <param name="OwnsAddress">Google сам управляет этим адресом (Gmail или Google Workspace), значит входящий — его владелец.</param>
public sealed record GoogleIdentity(string Subject, string Email, bool OwnsAddress, string FirstName, string LastName);

public interface IGoogleTokenVerifier
{
    /// <summary>Данные пользователя Google или null, если токен недействителен.</summary>
    Task<GoogleIdentity?> VerifyAsync(string credential, CancellationToken ct = default);
}

public interface IEmailSender
{
    /// <summary>false — почта не настроена и письмо до получателя не дойдёт.</summary>
    bool CanDeliver { get; }
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}

public sealed record StoredFile(string StoredName, string OriginalName, string ContentType, long SizeBytes);

public interface IFileStorage
{
    /// <summary>Безопасно сохраняет файл: проверяет расширение, размер и сигнатуру, генерирует имя на сервере.</summary>
    Task<StoredFile> SaveAsync(Stream content, string originalFileName, string declaredContentType, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storedName, CancellationToken ct = default);
    Task DeleteAsync(string storedName, CancellationToken ct = default);
}

public sealed class AuthOptions
{
    public const string Section = "Auth";
    public int RefreshTokenDays { get; set; } = 14;
    public bool RequireConfirmedEmail { get; set; } = true;
    /// <summary>Базовый URL Frontend для ссылок в письмах.</summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:3000";
    /// <summary>Client ID веб-приложения Google (не секрет). Пусто — вход через Google выключен.</summary>
    public string? GoogleClientId { get; set; }
}
