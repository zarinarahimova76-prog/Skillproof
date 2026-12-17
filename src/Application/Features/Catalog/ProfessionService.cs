using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;

namespace SkillProof.Application.Features.Catalog;

internal sealed class ProfessionService(IAppDbContext db, ICurrentUser currentUser, IAuditService audit) : IProfessionService
{
    private IQueryable<ProfessionDto> Projection(IQueryable<Profession> q) => q.Select(p => new ProfessionDto(
        p.Id, p.Name, p.Description, p.IsActive,
        p.Skills.OrderBy(s => s.Skill.Name).Select(s => new ProfessionSkillDto(s.SkillId, s.Skill.Name, s.IsCore)).ToList()));

    public async Task<IReadOnlyList<ProfessionDto>> GetAllAsync(bool includeInactive, CancellationToken ct)
    {
        var q = db.Professions.AsNoTracking().AsQueryable();
        if (!(includeInactive && currentUser.IsInRole(Roles.Admin))) q = q.Where(p => p.IsActive);
        return await Projection(q.OrderBy(p => p.Name)).ToListAsync(ct);
    }

    public async Task<ProfessionDto> GetAsync(Guid id, CancellationToken ct) =>
        await Projection(db.Professions.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Profession", id);

    public async Task<ProfessionDto> CreateAsync(ProfessionRequest r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (await db.Professions.AnyAsync(p => p.Name.ToLower() == name.ToLower(), ct))
            throw new ConflictException("A profession with this name already exists.");
        var entity = new Profession { Name = name, Description = r.Description?.Trim() };
        db.Professions.Add(entity);
        audit.Log("profession.created", nameof(Profession), entity.Id, name);
        await db.SaveChangesAsync(ct);
        return await GetAsync(entity.Id, ct);
    }

    public async Task<ProfessionDto> UpdateAsync(Guid id, ProfessionRequest r, CancellationToken ct)
    {
        var entity = await db.Professions.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Profession", id);
        var name = r.Name.Trim();
        if (await db.Professions.AnyAsync(p => p.Id != id && p.Name.ToLower() == name.ToLower(), ct))
            throw new ConflictException("A profession with this name already exists.");
        entity.Name = name;
        entity.Description = r.Description?.Trim();
        entity.IsActive = true;
        audit.Log("profession.updated", nameof(Profession), id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ProfessionDto> SetSkillsAsync(Guid id, SetProfessionSkillsRequest r, CancellationToken ct)
    {
        var entity = await db.Professions.Include(p => p.Skills).FirstOrDefaultAsync(p => p.Id == id, ct)
                     ?? throw new NotFoundException("Profession", id);
        var ids = r.Skills.Select(s => s.SkillId).ToList();
        var existing = await db.Skills.Where(s => ids.Contains(s.Id) && s.IsActive).Select(s => s.Id).ToListAsync(ct);
        var missing = ids.Except(existing).ToList();
        if (missing.Count > 0)
            throw new ValidationFailedException("Skills", $"Unknown skills: {string.Join(", ", missing)}");

        db.ProfessionSkills.RemoveRange(entity.Skills);
        foreach (var s in r.Skills)
            db.ProfessionSkills.Add(new ProfessionSkill { ProfessionId = id, SkillId = s.SkillId, IsCore = s.IsCore });
        audit.Log("profession.skills_updated", nameof(Profession), id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.Professions.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Profession", id);
        var used = await db.CandidateProfiles.AnyAsync(p => p.ProfessionId == id, ct)
                   || await db.PracticalTasks.AnyAsync(t => t.ProfessionId == id, ct)
                   || await db.Vacancies.AnyAsync(v => v.ProfessionId == id, ct);
        if (used)
        {
            entity.IsActive = false;
            audit.Log("profession.deactivated", nameof(Profession), id);
        }
        else
        {
            db.Professions.Remove(entity);
            audit.Log("profession.deleted", nameof(Profession), id);
        }
        await db.SaveChangesAsync(ct);
    }
}
