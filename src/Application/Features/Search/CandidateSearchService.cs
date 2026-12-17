using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Search;

internal sealed class CandidateSearchService(IAppDbContext db, ICurrentUser currentUser, ICandidateViewService view) : ICandidateSearchService
{
    private bool IsAdmin => currentUser.IsInRole(Roles.Admin);

    public async Task<PagedResult<CandidateSearchItemDto>> SearchAsync(CandidateSearchQuery q, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        // Приватные профили и деактивированные пользователи в поиск не попадают (кроме Admin).
        var query = db.CandidateProfiles.AsNoTracking().Where(p => p.User.IsActive);
        if (!IsAdmin) query = query.Where(p => p.Visibility != ProfileVisibility.Private);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(p => p.User.FirstName.ToLower().Contains(term) || p.User.LastName.ToLower().Contains(term)
                                     || (p.Headline != null && p.Headline.ToLower().Contains(term)));
        }
        if (q.ProfessionId.HasValue) query = query.Where(p => p.ProfessionId == q.ProfessionId);
        if (q.MinEducationLevel.HasValue) query = query.Where(p => p.EducationLevel >= q.MinEducationLevel);
        if (q.MinVerifiedScore.HasValue) query = query.Where(p => p.VerifiedScore >= q.MinVerifiedScore);
        if (q.MinExperienceYears.HasValue) query = query.Where(p => p.ExperienceYears >= q.MinExperienceYears);
        if (q.MaxExperienceYears.HasValue) query = query.Where(p => p.ExperienceYears <= q.MaxExperienceYears);
        if (q.OpenToWork.HasValue) query = query.Where(p => p.OpenToWork == q.OpenToWork);
        if (!string.IsNullOrWhiteSpace(q.Country)) { var c = q.Country.Trim().ToLower(); query = query.Where(p => p.Country != null && p.Country.ToLower() == c); }
        if (!string.IsNullOrWhiteSpace(q.City)) { var c = q.City.Trim().ToLower(); query = query.Where(p => p.City != null && p.City.ToLower() == c); }

        if (q.SkillIds is { Count: > 0 })
        {
            var ids = q.SkillIds.Distinct().ToList();
            var verifiedOnly = q.VerifiedSkillsOnly || q.MinSkillLevel.HasValue;
            var minLevel = q.MinSkillLevel;
            if (q.MatchAllSkills)
            {
                foreach (var id in ids)
                {
                    var skillId = id;
                    query = query.Where(p => p.Skills.Any(s => s.SkillId == skillId
                        && (!verifiedOnly || s.VerifiedLevel != null)
                        && (minLevel == null || s.VerifiedLevel >= minLevel)));
                }
            }
            else
            {
                query = query.Where(p => p.Skills.Any(s => ids.Contains(s.SkillId)
                    && (!verifiedOnly || s.VerifiedLevel != null)
                    && (minLevel == null || s.VerifiedLevel >= minLevel)));
            }
        }

        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("verifiedscore", false) => query.OrderBy(p => p.VerifiedScore),
            ("experience", true) => query.OrderByDescending(p => p.ExperienceYears).ThenByDescending(p => p.VerifiedScore),
            ("experience", false) => query.OrderBy(p => p.ExperienceYears),
            ("name", true) => query.OrderByDescending(p => p.User.LastName).ThenByDescending(p => p.User.FirstName),
            ("name", false) => query.OrderBy(p => p.User.LastName).ThenBy(p => p.User.FirstName),
            ("updatedat", true) => query.OrderByDescending(p => p.UpdatedAt),
            ("updatedat", false) => query.OrderBy(p => p.UpdatedAt),
            _ => query.OrderByDescending(p => p.VerifiedScore).ThenByDescending(p => p.VerifiedSkillsCount).ThenBy(p => p.Id)
        };

        var page = await query.Select(p => new CandidateCardRow(
                p.Id, p.User.FirstName + " " + p.User.LastName, p.Headline, p.Profession != null ? p.Profession.Name : null,
                p.Country, p.City, p.EducationLevel, p.ExperienceYears, p.OpenToWork, p.VerifiedScore, p.VerifiedSkillsCount,
                db.FavoriteCandidates.Any(f => f.EmployerUserId == userId && f.CandidateProfileId == p.Id)))
            .ToPagedAsync(q, ct);
        return await CandidateCards.ToItemsAsync(db, page, ct);
    }

    public Task<CandidateDetailDto> GetAsync(Guid profileId, CancellationToken ct) => view.GetViewAsync(profileId, applied: false, ct);
}

/// <summary>Карточка кандидата без списка навыков (навыки догружаются отдельным запросом — без APPLY/LATERAL).</summary>
internal sealed record CandidateCardRow(
    Guid ProfileId, string FullName, string? Headline, string? ProfessionName, string? Country, string? City,
    EducationLevel EducationLevel, int ExperienceYears, bool OpenToWork, double VerifiedScore, int VerifiedSkillsCount, bool IsFavorite);

internal static class CandidateCards
{
    public const int TopSkillsCount = 5;

    public static async Task<PagedResult<CandidateSearchItemDto>> ToItemsAsync(
        IAppDbContext db, PagedResult<CandidateCardRow> page, CancellationToken ct)
    {
        var top = await TopSkillsAsync(db, page.Items.Select(i => i.ProfileId), ct);
        var items = page.Items.Select(r => ToItem(r, top)).ToList();
        return new PagedResult<CandidateSearchItemDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public static CandidateSearchItemDto ToItem(CandidateCardRow r, IReadOnlyDictionary<Guid, IReadOnlyList<VerifiedSkillBadgeDto>> top) =>
        new(r.ProfileId, r.FullName, r.Headline, r.ProfessionName, r.Country, r.City, r.EducationLevel, r.ExperienceYears,
            r.OpenToWork, r.VerifiedScore, r.VerifiedSkillsCount, top.GetValueOrDefault(r.ProfileId) ?? [], r.IsFavorite);

    public static async Task<Dictionary<Guid, IReadOnlyList<VerifiedSkillBadgeDto>>> TopSkillsAsync(
        IAppDbContext db, IEnumerable<Guid> profileIds, CancellationToken ct)
    {
        var ids = profileIds.ToList();
        if (ids.Count == 0) return [];
        var rows = await db.CandidateSkills.AsNoTracking()
            .Where(s => ids.Contains(s.CandidateProfileId) && s.VerifiedLevel != null)
            .Select(s => new { s.CandidateProfileId, s.SkillId, s.Skill.Name, Level = s.VerifiedLevel!.Value, Score = s.VerifiedScore ?? 0 })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.CandidateProfileId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<VerifiedSkillBadgeDto>)g.OrderByDescending(x => x.Score).ThenBy(x => x.Name).Take(TopSkillsCount)
                .Select(x => new VerifiedSkillBadgeDto(x.SkillId, x.Name, x.Level, x.Score)).ToList());
    }
}

internal sealed class CandidateViewService(IAppDbContext db, ICurrentUser currentUser) : ICandidateViewService
{
    public async Task<CandidateDetailDto> GetViewAsync(Guid profileId, bool applied, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var p = await db.CandidateProfiles.AsNoTracking()
                    .Include(x => x.User).Include(x => x.Profession)
                    .Include(x => x.Experiences).Include(x => x.Educations)
                    .FirstOrDefaultAsync(x => x.Id == profileId, ct) ?? throw new NotFoundException("Candidate", profileId);

        var isAdmin = currentUser.IsInRole(Roles.Admin);
        // Приватный профиль «не существует» для работодателя, пока кандидат сам не откликнулся.
        if (!isAdmin && !applied && (p.Visibility == ProfileVisibility.Private || !p.User.IsActive))
            throw new NotFoundException("Candidate", profileId);

        var skills = await db.CandidateSkills.AsNoTracking().Where(s => s.CandidateProfileId == profileId)
            .OrderByDescending(s => s.VerifiedLevel).ThenBy(s => s.Skill.Name)
            .Select(s => new CandidateSkillView(s.SkillId, s.Skill.Name, s.Skill.Category.Name, s.VerifiedLevel != null,
                s.VerifiedLevel, s.VerifiedScore, s.DeclaredLevel, s.YearsOfExperience)).ToListAsync(ct);

        var tasks = await db.Assessments.AsNoTracking()
            .Where(a => a.Status == AssessmentStatus.Completed && a.Submission.Assignment.CandidateProfileId == profileId)
            .OrderByDescending(a => a.CompletedAt)
            .Select(a => new CandidateTaskResultView(a.Submission.Assignment.Task.Title, a.Submission.Assignment.Task.Difficulty, a.Percent, a.CompletedAt))
            .ToListAsync(ct);

        var showContacts = isAdmin || applied || p.ShowContacts;
        var isFavorite = await db.FavoriteCandidates.AnyAsync(f => f.EmployerUserId == userId && f.CandidateProfileId == profileId, ct);

        return new CandidateDetailDto(
            p.Id, p.User.FullName, p.Headline, p.Summary, p.Profession?.Name, p.Country, p.City, p.EducationLevel, p.ExperienceYears,
            p.ExpectedSalary, p.SalaryCurrency, p.OpenToWork, p.VerifiedScore, p.VerifiedSkillsCount, skills,
            p.Experiences.OrderByDescending(e => e.StartDate).Select(e => new CandidateExperienceView(e.CompanyName, e.Position, e.StartDate, e.EndDate, e.Description)).ToList(),
            p.Educations.OrderByDescending(e => e.StartYear).Select(e => new CandidateEducationView(e.Institution, e.Level, e.FieldOfStudy, e.StartYear, e.EndYear)).ToList(),
            tasks,
            showContacts ? new CandidateContactsDto(p.User.Email, p.Phone, p.GitHubUrl, p.LinkedInUrl) : null,
            isFavorite);
    }
}
