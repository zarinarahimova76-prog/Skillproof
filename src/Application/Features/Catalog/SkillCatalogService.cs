using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;

namespace SkillProof.Application.Features.Catalog;

internal sealed class SkillCatalogService(IAppDbContext db, ICurrentUser currentUser, IAuditService audit) : ISkillCatalogService
{
    public async Task<IReadOnlyList<SkillCategoryDto>> GetCategoriesAsync(CancellationToken ct) =>
        await db.SkillCategories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new SkillCategoryDto(c.Id, c.Name, c.Description, c.Skills.Count(s => s.IsActive))).ToListAsync(ct);

    public async Task<SkillCategoryDto> CreateCategoryAsync(SkillCategoryRequest r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (await db.SkillCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower(), ct))
            throw new ConflictException("A category with this name already exists.");
        var entity = new SkillCategory { Name = name, Description = r.Description?.Trim() };
        db.SkillCategories.Add(entity);
        audit.Log("skill_category.created", nameof(SkillCategory), entity.Id, name);
        await db.SaveChangesAsync(ct);
        return new SkillCategoryDto(entity.Id, entity.Name, entity.Description, 0);
    }

    public async Task<SkillCategoryDto> UpdateCategoryAsync(Guid id, SkillCategoryRequest r, CancellationToken ct)
    {
        var entity = await db.SkillCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Skill category", id);
        var name = r.Name.Trim();
        if (await db.SkillCategories.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower(), ct))
            throw new ConflictException("A category with this name already exists.");
        entity.Name = name;
        entity.Description = r.Description?.Trim();
        audit.Log("skill_category.updated", nameof(SkillCategory), id);
        await db.SaveChangesAsync(ct);
        var count = await db.Skills.CountAsync(s => s.CategoryId == id && s.IsActive, ct);
        return new SkillCategoryDto(entity.Id, entity.Name, entity.Description, count);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.SkillCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Skill category", id);
        if (await db.Skills.AnyAsync(s => s.CategoryId == id, ct))
            throw new ConflictException("The category contains skills and cannot be deleted.");
        db.SkillCategories.Remove(entity);
        audit.Log("skill_category.deleted", nameof(SkillCategory), id);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<SkillDto>> SearchSkillsAsync(SkillSearchQuery q, CancellationToken ct)
    {
        var query = db.Skills.AsNoTracking().AsQueryable();
        if (!(q.IncludeInactive && currentUser.IsInRole(Roles.Admin))) query = query.Where(s => s.IsActive);
        if (q.CategoryId.HasValue) query = query.Where(s => s.CategoryId == q.CategoryId);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(s => s.Name.ToLower().Contains(term));
        }
        query = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("category", true) => query.OrderByDescending(s => s.Category.Name).ThenBy(s => s.Name),
            ("category", false) => query.OrderBy(s => s.Category.Name).ThenBy(s => s.Name),
            (_, true) => query.OrderByDescending(s => s.Name),
            _ => query.OrderBy(s => s.Name)
        };
        return await query.Select(s => new SkillDto(s.Id, s.Name, s.Description, s.CategoryId, s.Category.Name, s.IsActive))
            .ToPagedAsync(q, ct);
    }

    public async Task<SkillDto> GetSkillAsync(Guid id, CancellationToken ct) =>
        await db.Skills.AsNoTracking().Where(s => s.Id == id)
            .Select(s => new SkillDto(s.Id, s.Name, s.Description, s.CategoryId, s.Category.Name, s.IsActive))
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Skill", id);

    public async Task<SkillDto> CreateSkillAsync(SkillRequest r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (!await db.SkillCategories.AnyAsync(c => c.Id == r.CategoryId, ct))
            throw new ValidationFailedException(nameof(r.CategoryId), "Category does not exist.");
        if (await db.Skills.AnyAsync(s => s.Name.ToLower() == name.ToLower(), ct))
            throw new ConflictException("A skill with this name already exists.");
        var entity = new Skill { Name = name, Description = r.Description?.Trim(), CategoryId = r.CategoryId };
        db.Skills.Add(entity);
        audit.Log("skill.created", nameof(Skill), entity.Id, name);
        await db.SaveChangesAsync(ct);
        return await GetSkillAsync(entity.Id, ct);
    }

    public async Task<SkillDto> UpdateSkillAsync(Guid id, SkillRequest r, CancellationToken ct)
    {
        var entity = await db.Skills.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Skill", id);
        var name = r.Name.Trim();
        if (!await db.SkillCategories.AnyAsync(c => c.Id == r.CategoryId, ct))
            throw new ValidationFailedException(nameof(r.CategoryId), "Category does not exist.");
        if (await db.Skills.AnyAsync(s => s.Id != id && s.Name.ToLower() == name.ToLower(), ct))
            throw new ConflictException("A skill with this name already exists.");
        entity.Name = name;
        entity.Description = r.Description?.Trim();
        entity.CategoryId = r.CategoryId;
        entity.IsActive = true;
        audit.Log("skill.updated", nameof(Skill), id);
        await db.SaveChangesAsync(ct);
        return await GetSkillAsync(id, ct);
    }

    public async Task DeleteSkillAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.Skills.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Skill", id);
        var used = await db.CandidateSkills.AnyAsync(x => x.SkillId == id, ct)
                   || await db.TaskSkills.AnyAsync(x => x.SkillId == id, ct)
                   || await db.VacancySkills.AnyAsync(x => x.SkillId == id, ct)
                   || await db.ProfessionSkills.AnyAsync(x => x.SkillId == id, ct)
                   || await db.AssessmentCriteria.AnyAsync(x => x.SkillId == id, ct);
        if (used)
        {
            entity.IsActive = false;
            audit.Log("skill.deactivated", nameof(Skill), id);
        }
        else
        {
            db.Skills.Remove(entity);
            audit.Log("skill.deleted", nameof(Skill), id);
        }
        await db.SaveChangesAsync(ct);
    }
}
