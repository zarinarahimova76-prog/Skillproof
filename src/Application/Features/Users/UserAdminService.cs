using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Auth;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Users;

internal sealed class UserAdminService(
    IAppDbContext db, UserManager<ApplicationUser> userManager, ICurrentUser currentUser,
    ITransactionRunner tx, IAuditService audit, TimeProvider clock) : IUserAdminService
{
    public async Task<PagedResult<UserDto>> SearchAsync(UserSearchQuery q, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(u => u.Email!.ToLower().Contains(term) || u.FirstName.ToLower().Contains(term) || u.LastName.ToLower().Contains(term));
        }
        if (q.IsActive.HasValue) query = query.Where(u => u.IsActive == q.IsActive);
        if (!string.IsNullOrWhiteSpace(q.Role))
        {
            var role = q.Role.Trim().ToUpperInvariant();
            query = query.Where(u => db.UserRoles
                .Any(ur => ur.UserId == u.Id && db.AppRoles.Any(r => r.Id == ur.RoleId && r.NormalizedName == role)));
        }
        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("email", true) => query.OrderByDescending(u => u.Email),
            ("email", false) => query.OrderBy(u => u.Email),
            ("createdat", false) => query.OrderBy(u => u.CreatedAt),
            _ => query.OrderByDescending(u => u.CreatedAt)
        };

        var page = await query.ToPagedAsync(q, ct);
        var ids = page.Items.Select(u => u.Id).ToList();
        var roles = await (from ur in db.UserRoles
                           join r in db.AppRoles on ur.RoleId equals r.Id
                           where ids.Contains(ur.UserId)
                           select new { ur.UserId, r.Name }).ToListAsync(ct);
        var map = roles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Name!).ToList());
        return new PagedResult<UserDto>(
            page.Items.Select(u => ToDto(u, map.GetValueOrDefault(u.Id) ?? [])).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<UserDto> GetAsync(Guid id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User", id);
        var roles = await userManager.GetRolesAsync(user);
        return ToDto(user, roles.ToList());
    }

    public async Task<UserDto> CreateStaffAsync(CreateStaffUserRequest r, CancellationToken ct)
    {
        var user = new ApplicationUser
        {
            Email = r.Email.Trim(),
            UserName = r.Email.Trim(),
            FirstName = r.FirstName.Trim(),
            LastName = r.LastName.Trim(),
            EmailConfirmed = true // учётные записи сотрудников создаёт администратор
        };
        await tx.ExecuteAsync(async token =>
        {
            var created = await userManager.CreateAsync(user, r.Password);
            if (!created.Succeeded) throw AuthService.ToException(created);
            var role = await userManager.AddToRoleAsync(user, r.Role);
            if (!role.Succeeded) throw AuthService.ToException(role);
            audit.Log("user.staff_created", nameof(ApplicationUser), user.Id, r.Role);
            await db.SaveChangesAsync(token);
        }, ct);
        return ToDto(user, [r.Role]);
    }

    public async Task<UserDto> SetActiveAsync(Guid id, SetUserActiveRequest r, CancellationToken ct)
    {
        if (id == currentUser.UserId) throw new BusinessRuleException("You cannot change your own activation status.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User", id);
        user.IsActive = r.IsActive;
        if (!r.IsActive)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var tokens = await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync(ct);
            foreach (var t in tokens) { t.RevokedAt = now; t.ReasonRevoked = "user-deactivated"; }
        }
        audit.Log(r.IsActive ? "user.activated" : "user.deactivated", nameof(ApplicationUser), id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQuery q, CancellationToken ct)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (q.UserId.HasValue) query = query.Where(l => l.UserId == q.UserId);
        if (!string.IsNullOrWhiteSpace(q.Action)) query = query.Where(l => l.Action == q.Action);
        if (!string.IsNullOrWhiteSpace(q.EntityType)) query = query.Where(l => l.EntityType == q.EntityType);
        if (q.From.HasValue) query = query.Where(l => l.CreatedAt >= q.From);
        if (q.To.HasValue) query = query.Where(l => l.CreatedAt <= q.To);
        query = q.Descending ? query.OrderBy(l => l.CreatedAt) : query.OrderByDescending(l => l.CreatedAt);
        return await query.Select(l => new AuditLogDto(l.Id, l.UserId, l.Action, l.EntityType, l.EntityId, l.Details, l.IpAddress, l.CreatedAt))
            .ToPagedAsync(q, ct);
    }

    public async Task<PlatformStatsDto> GetStatsAsync(CancellationToken ct)
    {
        async Task<int> CountRole(string role) =>
            await (from ur in db.UserRoles
                   join r in db.AppRoles on ur.RoleId equals r.Id
                   where r.Name == role select ur.UserId).CountAsync(ct);

        return new PlatformStatsDto(
            await db.Users.CountAsync(ct), await CountRole(Roles.Candidate), await CountRole(Roles.Employer), await CountRole(Roles.Evaluator),
            await db.PracticalTasks.CountAsync(t => t.Status == PracticalTaskStatus.Published, ct),
            await db.Submissions.CountAsync(s => s.Status == SubmissionStatus.Submitted, ct),
            await db.Assessments.CountAsync(a => a.Status == AssessmentStatus.Completed, ct),
            await db.CandidateSkills.CountAsync(s => s.VerifiedLevel != null, ct),
            await db.Vacancies.CountAsync(v => v.Status == VacancyStatus.Published, ct),
            await db.JobApplications.CountAsync(ct),
            await db.Companies.CountAsync(ct));
    }

    private static UserDto ToDto(ApplicationUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.Email!, u.FirstName, u.LastName, u.IsActive, u.EmailConfirmed, roles, u.CreatedAt, u.LastLoginAt);
}
