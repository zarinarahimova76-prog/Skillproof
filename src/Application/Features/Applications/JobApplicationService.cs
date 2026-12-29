using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Search;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;
using SkillProof.Domain.Rules;

namespace SkillProof.Application.Features.Applications;

internal sealed class JobApplicationService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles, ICandidateViewService candidateView,
    IAuditService audit, INotifier notifier, TimeProvider clock) : IJobApplicationService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<ApplicationDto> ApplyAsync(Guid vacancyId, ApplyRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var vacancy = await db.Vacancies.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vacancyId, ct)
                      ?? throw new NotFoundException("Vacancy", vacancyId);
        if (vacancy.Status != VacancyStatus.Published)
            throw new BusinessRuleException("The vacancy is not open for applications.");
        if (vacancy.SourceUrl is not null)
            throw new BusinessRuleException("Откликнуться на эту вакансию можно только на сайте, где она размещена.");

        // Повторный отклик запрещён (в том числе после отзыва): проверка + уникальный индекс как страховка от гонки.
        if (await db.JobApplications.AnyAsync(a => a.VacancyId == vacancyId && a.CandidateProfileId == profileId, ct))
            throw new ConflictException("You have already applied to this vacancy.");

        var application = new JobApplication
        {
            VacancyId = vacancyId, CandidateProfileId = profileId, CoverLetter = r.CoverLetter?.Trim(),
            Status = ApplicationStatus.Pending, StatusChangedAt = Now
        };
        db.JobApplications.Add(application);

        var candidateName = await db.CandidateProfiles.Where(p => p.Id == profileId).Select(p => p.User.FirstName + " " + p.User.LastName).FirstAsync(ct);
        notifier.Notify(vacancy.CreatedByUserId, NotificationType.ApplicationReceived, "New application",
            $"{candidateName} applied to '{vacancy.Title}'.", application.Id);
        audit.Log("application.created", nameof(JobApplication), application.Id, $"vacancy={vacancyId}");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("You have already applied to this vacancy."); }
        return await LoadAsync(application.Id, ct);
    }

    public async Task<PagedResult<ApplicationDto>> GetMineAsync(MyApplicationQuery q, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var query = db.JobApplications.AsNoTracking().Where(a => a.CandidateProfileId == profileId);
        if (q.Status.HasValue) query = query.Where(a => a.Status == q.Status);
        query = q.Descending && q.SortBy is not null ? query.OrderBy(a => a.CreatedAt) : query.OrderByDescending(a => a.CreatedAt);
        return await query.Select(Projection(false)).ToPagedAsync(q, ct);
    }

    public async Task<ApplicationDto> WithdrawAsync(Guid id, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var a = await db.JobApplications.Include(x => x.Vacancy).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Application", id);
        if (a.CandidateProfileId != profileId) throw new ForbiddenException();
        if (!ApplicationStatusRules.CanCandidateWithdraw(a.Status))
            throw new BusinessRuleException($"An application with status {a.Status} cannot be withdrawn.");

        a.Status = ApplicationStatus.Withdrawn;
        a.StatusChangedAt = Now;
        notifier.Notify(a.Vacancy.CreatedByUserId, NotificationType.ApplicationWithdrawn, "Application withdrawn",
            $"A candidate withdrew the application to '{a.Vacancy.Title}'.", a.Id);
        audit.Log("application.withdrawn", nameof(JobApplication), id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    public async Task<PagedResult<ApplicationDto>> GetForVacancyAsync(Guid vacancyId, VacancyApplicationQuery q, CancellationToken ct)
    {
        var companyId = await db.Vacancies.Where(v => v.Id == vacancyId).Select(v => (Guid?)v.CompanyId).FirstOrDefaultAsync(ct)
                        ?? throw new NotFoundException("Vacancy", vacancyId);
        await profiles.EnsureCompanyAccessAsync(companyId, CompanyMemberRole.Recruiter, ct);

        var query = db.JobApplications.AsNoTracking().Where(a => a.VacancyId == vacancyId);
        if (q.Status.HasValue) query = query.Where(a => a.Status == q.Status);
        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("verifiedscore", true) => query.OrderByDescending(a => a.CandidateProfile.VerifiedScore),
            ("verifiedscore", false) => query.OrderBy(a => a.CandidateProfile.VerifiedScore),
            ("appliedat", false) => query.OrderBy(a => a.CreatedAt),
            _ => query.OrderByDescending(a => a.CreatedAt)
        };
        return await query.Select(Projection(true)).ToPagedAsync(q, ct);
    }

    public async Task<ApplicationDetailDto> GetDetailAsync(Guid id, CancellationToken ct)
    {
        var a = await db.JobApplications.AsNoTracking().Include(x => x.Vacancy).Include(x => x.CandidateProfile)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Application", id);

        var isOwner = a.CandidateProfile.UserId == currentUser.UserId;
        if (!isOwner) await profiles.EnsureCompanyAccessAsync(a.Vacancy.CompanyId, CompanyMemberRole.Recruiter, ct);

        var dto = await LoadAsync(id, ct);
        // Работодатель видит полный профиль откликнувшегося кандидата; кандидат внутренние заметки не видит.
        if (isOwner) dto = dto with { EmployerNote = null };
        var candidate = await candidateView.GetViewAsync(a.CandidateProfileId, applied: true, ct);
        return new ApplicationDetailDto(dto, candidate);
    }

    public async Task<ApplicationDto> UpdateStatusAsync(Guid id, UpdateApplicationStatusRequest r, CancellationToken ct)
    {
        var a = await db.JobApplications.Include(x => x.Vacancy).Include(x => x.CandidateProfile)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Application", id);
        await profiles.EnsureCompanyAccessAsync(a.Vacancy.CompanyId, CompanyMemberRole.Recruiter, ct);

        if (!ApplicationStatusRules.CanEmployerMove(a.Status, r.Status))
            throw new BusinessRuleException($"Transition {a.Status} -> {r.Status} is not allowed.");

        a.Status = r.Status;
        a.StatusChangedAt = Now;
        if (r.Note is not null) a.EmployerNote = r.Note.Trim();
        notifier.Notify(a.CandidateProfile.UserId, NotificationType.ApplicationStatusChanged, "Application status changed",
            $"Your application to '{a.Vacancy.Title}' is now {r.Status}.", a.Id);
        audit.Log("application.status_changed", nameof(JobApplication), id, r.Status.ToString());
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    private async Task<ApplicationDto> LoadAsync(Guid id, CancellationToken ct) =>
        await db.JobApplications.AsNoTracking().Where(a => a.Id == id).Select(Projection(true)).FirstAsync(ct);

    private static System.Linq.Expressions.Expression<Func<JobApplication, ApplicationDto>> Projection(bool includeNote) => a =>
        new ApplicationDto(a.Id, a.VacancyId, a.Vacancy.Title, a.Vacancy.CompanyId, a.Vacancy.Company.Name,
            a.CandidateProfileId, a.CandidateProfile.User.FirstName + " " + a.CandidateProfile.User.LastName,
            a.CoverLetter, a.Status, a.CreatedAt, a.StatusChangedAt, includeNote ? a.EmployerNote : null,
            a.CandidateProfile.VerifiedScore, a.CandidateProfile.VerifiedSkillsCount);
}
