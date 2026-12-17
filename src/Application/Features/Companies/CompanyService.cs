using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Companies;

internal sealed class CompanyService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles,
    ITransactionRunner tx, IAuditService audit) : ICompanyService
{
    private static CompanyDto ToDto(Company c) =>
        new(c.Id, c.Name, c.Description, c.Website, c.Industry, c.Location, c.EmployeesCount, c.IsVerified, c.CreatedAt);

    public async Task<CompanyDto> CreateAsync(CompanyRequest r, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var company = new Company { CreatedByUserId = userId };
        Apply(company, r);

        // Компания и членство владельца создаются атомарно.
        await tx.ExecuteAsync(async token =>
        {
            db.Companies.Add(company);
            db.CompanyMembers.Add(new CompanyMember { CompanyId = company.Id, UserId = userId, Role = CompanyMemberRole.Owner });
            audit.Log("company.created", nameof(Company), company.Id, company.Name);
            await db.SaveChangesAsync(token);
        }, ct);
        return ToDto(company);
    }

    public async Task<CompanyDto> GetAsync(Guid id, CancellationToken ct) =>
        ToDto(await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
              ?? throw new NotFoundException("Company", id));

    public async Task<PagedResult<CompanyDto>> SearchAsync(CompanySearchQuery q, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(c => c.Name.ToLower().Contains(term));
        }
        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("createdat", true) => query.OrderByDescending(c => c.CreatedAt),
            ("createdat", false) => query.OrderBy(c => c.CreatedAt),
            (_, true) => query.OrderByDescending(c => c.Name),
            _ => query.OrderBy(c => c.Name)
        };
        return await query.ToPagedAsync(q, ToDto, ct);
    }

    public async Task<IReadOnlyList<CompanyDto>> GetMineAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var list = await db.CompanyMembers.Where(m => m.UserId == userId).Select(m => m.Company)
            .AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<CompanyDto> UpdateAsync(Guid id, CompanyRequest r, CancellationToken ct)
    {
        await profiles.EnsureCompanyAccessAsync(id, CompanyMemberRole.Manager, ct);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Company", id);
        Apply(company, r);
        audit.Log("company.updated", nameof(Company), id);
        await db.SaveChangesAsync(ct);
        return ToDto(company);
    }

    public async Task<IReadOnlyList<CompanyMemberDto>> GetMembersAsync(Guid id, CancellationToken ct)
    {
        await profiles.EnsureCompanyAccessAsync(id, CompanyMemberRole.Recruiter, ct);
        return await db.CompanyMembers.Where(m => m.CompanyId == id)
            .OrderByDescending(m => m.Role).ThenBy(m => m.User.LastName)
            .Select(m => new CompanyMemberDto(m.UserId, m.User.FirstName + " " + m.User.LastName, m.User.Email!, m.Role))
            .ToListAsync(ct);
    }

    public async Task<CompanyMemberDto> AddMemberAsync(Guid id, AddCompanyMemberRequest r, CancellationToken ct)
    {
        await profiles.EnsureCompanyAccessAsync(id, CompanyMemberRole.Owner, ct);
        if (!await db.Companies.AnyAsync(c => c.Id == id, ct)) throw new NotFoundException("Company", id);

        var email = r.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == email, ct)
                   ?? throw new NotFoundException("User with this email was not found.");
        var isEmployer = await db.EmployerProfiles.AnyAsync(p => p.UserId == user.Id, ct);
        if (!isEmployer) throw new BusinessRuleException("Only users registered as employers can join a company.");
        if (await db.CompanyMembers.AnyAsync(m => m.CompanyId == id && m.UserId == user.Id, ct))
            throw new ConflictException("User is already a member of this company.");

        db.CompanyMembers.Add(new CompanyMember { CompanyId = id, UserId = user.Id, Role = r.Role });
        audit.Log("company.member_added", nameof(Company), id, $"{user.Id}:{r.Role}");
        await db.SaveChangesAsync(ct);
        return new CompanyMemberDto(user.Id, user.FullName, user.Email!, r.Role);
    }

    public async Task RemoveMemberAsync(Guid id, Guid userId, CancellationToken ct)
    {
        await profiles.EnsureCompanyAccessAsync(id, CompanyMemberRole.Owner, ct);
        var member = await db.CompanyMembers.FirstOrDefaultAsync(m => m.CompanyId == id && m.UserId == userId, ct)
                     ?? throw new NotFoundException("Company member", userId);
        if (member.Role == CompanyMemberRole.Owner)
            throw new BusinessRuleException("The company owner cannot be removed.");
        db.CompanyMembers.Remove(member);
        audit.Log("company.member_removed", nameof(Company), id, userId.ToString());
        await db.SaveChangesAsync(ct);
    }

    public async Task<CompanyDto> SetVerifiedAsync(Guid id, SetCompanyVerifiedRequest r, CancellationToken ct)
    {
        if (!currentUser.IsInRole(Roles.Admin)) throw new ForbiddenException();
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Company", id);
        company.IsVerified = r.IsVerified;
        audit.Log("company.verification_changed", nameof(Company), id, r.IsVerified.ToString());
        await db.SaveChangesAsync(ct);
        return ToDto(company);
    }

    private static void Apply(Company c, CompanyRequest r)
    {
        c.Name = r.Name.Trim();
        c.Description = r.Description?.Trim();
        c.Website = r.Website?.Trim();
        c.Industry = r.Industry?.Trim();
        c.Location = r.Location?.Trim();
        c.EmployeesCount = r.EmployeesCount;
    }
}
