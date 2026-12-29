using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Vacancies;

internal sealed class VacancyService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles, ITransactionRunner tx,
    IAuditService audit, TimeProvider clock) : IVacancyService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool IsAdmin => currentUser.IsInRole(Roles.Admin);

    public async Task<PagedResult<VacancyListItemDto>> SearchAsync(VacancySearchQuery q, CancellationToken ct)
    {
        var query = db.Vacancies.AsNoTracking().Where(v => v.Status == VacancyStatus.Published);
        if (q.CompanyId.HasValue) query = query.Where(v => v.CompanyId == q.CompanyId);
        if (q.ProfessionId.HasValue) query = query.Where(v => v.ProfessionId == q.ProfessionId);
        if (q.Seniority.HasValue) query = query.Where(v => v.Seniority == q.Seniority);
        if (q.WorkFormat.HasValue) query = query.Where(v => v.WorkFormat == q.WorkFormat);
        if (q.EmploymentType.HasValue) query = query.Where(v => v.EmploymentType == q.EmploymentType);
        if (q.SalaryFrom.HasValue) query = query.Where(v => (v.SalaryMax ?? v.SalaryMin) >= q.SalaryFrom);
        if (!string.IsNullOrWhiteSpace(q.Location)) { var l = q.Location.Trim().ToLower(); query = query.Where(v => v.Location != null && v.Location.ToLower().Contains(l)); }
        if (q.SkillIds is { Count: > 0 })
        {
            var ids = q.SkillIds.Distinct().ToList();
            query = query.Where(v => v.Skills.Any(s => ids.Contains(s.SkillId)));
        }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Trim().ToLower();
            query = query.Where(v => v.Title.ToLower().Contains(t) || v.Description.ToLower().Contains(t) || (v.EmployerName ?? v.Company.Name).ToLower().Contains(t));
        }

        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("salary", true) => query.OrderByDescending(v => v.SalaryMax ?? v.SalaryMin),
            ("salary", false) => query.OrderBy(v => v.SalaryMax ?? v.SalaryMin),
            ("title", true) => query.OrderByDescending(v => v.Title),
            ("title", false) => query.OrderBy(v => v.Title),
            ("publishedat", false) => query.OrderBy(v => v.PublishedAt),
            _ => query.OrderByDescending(v => v.PublishedAt)
        };
        return await query.Select(ListProjection(false)).ToPagedAsync(q, ct);
    }

    public async Task<PagedResult<VacancyListItemDto>> GetMineAsync(MyVacancyQuery q, CancellationToken ct)
    {
        var query = db.Vacancies.AsNoTracking().AsQueryable();
        if (!IsAdmin)
        {
            var userId = currentUser.RequiredUserId();
            query = query.Where(v => v.Company.Members.Any(m => m.UserId == userId));
        }
        if (q.Status.HasValue) query = query.Where(v => v.Status == q.Status);
        if (q.CompanyId.HasValue) query = query.Where(v => v.CompanyId == q.CompanyId);
        if (!string.IsNullOrWhiteSpace(q.Search)) { var t = q.Search.Trim().ToLower(); query = query.Where(v => v.Title.ToLower().Contains(t)); }
        query = q.SortBy?.ToLowerInvariant() == "title"
            ? (q.Descending ? query.OrderByDescending(v => v.Title) : query.OrderBy(v => v.Title))
            : (q.Descending ? query.OrderBy(v => v.CreatedAt) : query.OrderByDescending(v => v.CreatedAt));
        return await query.Select(ListProjection(true)).ToPagedAsync(q, ct);
    }

    public async Task<VacancyDto> GetAsync(Guid id, CancellationToken ct)
    {
        var v = await db.Vacancies.AsNoTracking().Include(x => x.Company).Include(x => x.Profession)
                    .Include(x => x.Skills).ThenInclude(s => s.Skill)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Vacancy", id);

        var role = currentUser.IsInRole(Roles.Candidate) ? null : await profiles.GetCompanyRoleAsync(v.CompanyId, ct);
        var isMember = role.HasValue;
        if (v.Status != VacancyStatus.Published && !isMember) throw new NotFoundException("Vacancy", id);

        int? applications = isMember ? await db.JobApplications.CountAsync(a => a.VacancyId == id, ct) : null;
        return ToDto(v, applications);
    }

    public async Task<VacancyDto> CreateAsync(CreateVacancyRequest r, CancellationToken ct)
    {
        await profiles.EnsureCompanyAccessAsync(r.CompanyId, CompanyMemberRole.Recruiter, ct);
        if (!await db.Companies.AnyAsync(c => c.Id == r.CompanyId, ct)) throw new NotFoundException("Company", r.CompanyId);
        await ValidateReferencesAsync(r, ct);

        var vacancy = new Vacancy { CompanyId = r.CompanyId, CreatedByUserId = currentUser.RequiredUserId(), Status = VacancyStatus.Draft };
        Apply(vacancy, r);
        await tx.ExecuteAsync(async token =>
        {
            db.Vacancies.Add(vacancy);
            audit.Log("vacancy.created", nameof(Vacancy), vacancy.Id, vacancy.Title);
            await db.SaveChangesAsync(token);
        }, ct);
        return await GetAsync(vacancy.Id, ct);
    }

    public async Task<VacancyDto> UpdateAsync(Guid id, VacancyRequest r, CancellationToken ct)
    {
        var v = await db.Vacancies.Include(x => x.Skills).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Vacancy", id);
        await profiles.EnsureCompanyAccessAsync(v.CompanyId, CompanyMemberRole.Recruiter, ct);
        if (v.Status is VacancyStatus.Closed or VacancyStatus.Archived)
            throw new BusinessRuleException("Closed or archived vacancies cannot be edited.");
        await ValidateReferencesAsync(r, ct);

        await tx.ExecuteAsync(async token =>
        {
            Apply(v, r);
            audit.Log("vacancy.updated", nameof(Vacancy), id);
            await db.SaveChangesAsync(token);
        }, ct);
        return await GetAsync(id, ct);
    }

    public async Task<VacancyDto> PublishAsync(Guid id, CancellationToken ct)
    {
        var v = await db.Vacancies.Include(x => x.Skills).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Vacancy", id);
        await profiles.EnsureCompanyAccessAsync(v.CompanyId, CompanyMemberRole.Recruiter, ct);
        if (v.Status is not (VacancyStatus.Draft or VacancyStatus.Closed))
            throw new BusinessRuleException("Only draft or closed vacancies can be published.");
        if (v.Skills.Count == 0) throw new BusinessRuleException("Specify at least one required skill before publishing.");

        v.Status = VacancyStatus.Published;
        v.PublishedAt ??= Now;
        v.ClosedAt = null;
        audit.Log("vacancy.published", nameof(Vacancy), id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<VacancyDto> CloseAsync(Guid id, CancellationToken ct)
    {
        var v = await db.Vacancies.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Vacancy", id);
        await profiles.EnsureCompanyAccessAsync(v.CompanyId, CompanyMemberRole.Recruiter, ct);
        if (v.Status != VacancyStatus.Published) throw new BusinessRuleException("Only published vacancies can be closed.");
        v.Status = VacancyStatus.Closed;
        v.ClosedAt = Now;
        audit.Log("vacancy.closed", nameof(Vacancy), id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<VacancyDto> ArchiveAsync(Guid id, CancellationToken ct)
    {
        var v = await db.Vacancies.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Vacancy", id);
        await profiles.EnsureCompanyAccessAsync(v.CompanyId, CompanyMemberRole.Recruiter, ct);
        if (v.Status == VacancyStatus.Archived) throw new BusinessRuleException("Vacancy is already archived.");
        v.ClosedAt ??= Now;
        v.Status = VacancyStatus.Archived;
        audit.Log("vacancy.archived", nameof(Vacancy), id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---- helpers ----

    private async Task ValidateReferencesAsync(VacancyRequest r, CancellationToken ct)
    {
        if (r.ProfessionId.HasValue && !await db.Professions.AnyAsync(p => p.Id == r.ProfessionId && p.IsActive, ct))
            throw new ValidationFailedException(nameof(r.ProfessionId), "Profession does not exist.");
        var ids = r.Skills.Select(s => s.SkillId).ToList();
        var count = await db.Skills.CountAsync(s => ids.Contains(s.Id) && s.IsActive, ct);
        if (count != ids.Count) throw new ValidationFailedException(nameof(r.Skills), "Some skills do not exist or are inactive.");
    }

    private void Apply(Vacancy v, VacancyRequest r)
    {
        v.Title = r.Title.Trim();
        v.Description = r.Description.Trim();
        v.Requirements = r.Requirements?.Trim();
        v.ProfessionId = r.ProfessionId;
        v.Seniority = r.Seniority;
        v.WorkFormat = r.WorkFormat;
        v.EmploymentType = r.EmploymentType;
        v.Location = r.Location?.Trim();
        v.SalaryMin = r.SalaryMin;
        v.SalaryMax = r.SalaryMax;
        v.SalaryCurrency = r.SalaryCurrency?.ToUpperInvariant();

        var wanted = r.Skills.ToDictionary(s => s.SkillId);
        foreach (var existing in v.Skills.Where(s => !wanted.ContainsKey(s.SkillId)).ToList())
        {
            db.VacancySkills.Remove(existing);
        }
        foreach (var (skillId, req) in wanted)
        {
            var current = v.Skills.FirstOrDefault(s => s.SkillId == skillId);
            if (current is null) db.VacancySkills.Add(new VacancySkill { Vacancy = v, SkillId = skillId, IsRequired = req.IsRequired, MinLevel = req.MinLevel });
            else { current.IsRequired = req.IsRequired; current.MinLevel = req.MinLevel; }
        }
    }

    private static System.Linq.Expressions.Expression<Func<Vacancy, VacancyListItemDto>> ListProjection(bool withCounts) => v =>
        new VacancyListItemDto(v.Id, v.CompanyId, v.EmployerName ?? v.Company.Name, v.Title, v.Seniority, v.WorkFormat, v.EmploymentType,
            v.Location, v.SalaryMin, v.SalaryMax, v.SalaryCurrency, v.Status, v.PublishedAt,
            v.Skills.Select(s => s.Skill.Name).ToList(), withCounts ? v.Applications.Count : (int?)null, v.SourceName);

    private static VacancyDto ToDto(Vacancy v, int? applications) => new(
        v.Id, v.CompanyId, v.EmployerName ?? v.Company.Name, v.SourceUrl == null && v.Company.IsVerified, v.Title, v.Description, v.Requirements,
        v.ProfessionId, v.Profession?.Name, v.Seniority, v.WorkFormat, v.EmploymentType, v.Location,
        v.SalaryMin, v.SalaryMax, v.SalaryCurrency, v.Status, v.CreatedAt, v.PublishedAt, v.ClosedAt,
        v.Skills.OrderByDescending(s => s.IsRequired).ThenBy(s => s.Skill.Name)
            .Select(s => new VacancySkillDto(s.SkillId, s.Skill.Name, s.IsRequired, s.MinLevel)).ToList(),
        applications, v.SourceName, v.SourceUrl);
}
