using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Common;

/// <summary>Определение профиля и ролей текущего пользователя + проверки членства в компании.</summary>
public interface ICurrentProfiles
{
    Task<CandidateProfile> GetCandidateAsync(CancellationToken ct);
    Task<Guid> GetCandidateIdAsync(CancellationToken ct);
    /// <summary>Роль пользователя в компании; Admin считается Owner. null — не участник.</summary>
    Task<CompanyMemberRole?> GetCompanyRoleAsync(Guid companyId, CancellationToken ct);
    Task EnsureCompanyAccessAsync(Guid companyId, CompanyMemberRole minimum, CancellationToken ct);
    Task<List<Guid>> GetMyCompanyIdsAsync(CancellationToken ct);
}

internal sealed class CurrentProfiles(IAppDbContext db, ICurrentUser user) : ICurrentProfiles
{
    public async Task<CandidateProfile> GetCandidateAsync(CancellationToken ct)
    {
        var userId = user.RequiredUserId();
        return await db.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct)
               ?? throw new ForbiddenException("Candidate profile is required.");
    }

    public async Task<Guid> GetCandidateIdAsync(CancellationToken ct)
    {
        var userId = user.RequiredUserId();
        return await db.CandidateProfiles.Where(p => p.UserId == userId).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct)
               ?? throw new ForbiddenException("Candidate profile is required.");
    }

    public async Task<CompanyMemberRole?> GetCompanyRoleAsync(Guid companyId, CancellationToken ct)
    {
        if (user.IsInRole(SkillProof.Domain.Common.Roles.Admin)) return CompanyMemberRole.Owner;
        var userId = user.RequiredUserId();
        return await db.CompanyMembers.Where(m => m.CompanyId == companyId && m.UserId == userId)
            .Select(m => (CompanyMemberRole?)m.Role).FirstOrDefaultAsync(ct);
    }

    public async Task EnsureCompanyAccessAsync(Guid companyId, CompanyMemberRole minimum, CancellationToken ct)
    {
        var role = await GetCompanyRoleAsync(companyId, ct);
        if (role is null || role < minimum) throw new ForbiddenException("You do not have access to this company.");
    }

    public Task<List<Guid>> GetMyCompanyIdsAsync(CancellationToken ct)
    {
        var userId = user.RequiredUserId();
        return db.CompanyMembers.Where(m => m.UserId == userId).Select(m => m.CompanyId).ToListAsync(ct);
    }
}
