using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;

namespace SkillProof.Application.Features.Profiles;

internal sealed class EmployerProfileService(IAppDbContext db, ICurrentUser currentUser, IAuditService audit) : IEmployerProfileService
{
    public async Task<EmployerProfileDto> GetMineAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        return await LoadAsync(userId, ct);
    }

    public async Task<EmployerProfileDto> UpdateMineAsync(UpdateEmployerProfileRequest r, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var profile = await db.EmployerProfiles.Include(p => p.User).FirstOrDefaultAsync(p => p.UserId == userId, ct)
                      ?? throw new ForbiddenException("Employer profile is required.");
        profile.User.FirstName = r.FirstName.Trim();
        profile.User.LastName = r.LastName.Trim();
        profile.PositionTitle = r.PositionTitle?.Trim();
        profile.Phone = r.Phone?.Trim();
        audit.Log("employer.profile_updated", "EmployerProfile", profile.Id);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(userId, ct);
    }

    private async Task<EmployerProfileDto> LoadAsync(Guid userId, CancellationToken ct)
    {
        var p = await db.EmployerProfiles.AsNoTracking().Include(x => x.User)
                    .FirstOrDefaultAsync(x => x.UserId == userId, ct)
                ?? throw new ForbiddenException("Employer profile is required.");
        var companies = await db.CompanyMembers.Where(m => m.UserId == userId)
            .Select(m => new EmployerCompanyDto(m.CompanyId, m.Company.Name, m.Role)).ToListAsync(ct);
        return new EmployerProfileDto(p.Id, p.UserId, p.User.FirstName, p.User.LastName, p.User.Email!,
            p.PositionTitle, p.Phone, companies);
    }
}
