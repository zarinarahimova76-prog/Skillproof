using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Domain.Entities;

namespace SkillProof.Application.Features.Profiles;

internal sealed class CandidateProfileService(
    IAppDbContext db, ICurrentUser currentUser, ICurrentProfiles profiles, IAuditService audit) : ICandidateProfileService
{
    public async Task<CandidateProfileDto> GetMineAsync(CancellationToken ct)
    {
        var id = await profiles.GetCandidateIdAsync(ct);
        return await CandidateProfileMapper.LoadAsync(db, id, ct);
    }

    public async Task<CandidateProfileDto> UpdateMineAsync(UpdateCandidateProfileRequest r, CancellationToken ct)
    {
        var profile = await profiles.GetCandidateAsync(ct);

        if (r.ProfessionId.HasValue &&
            !await db.Professions.AnyAsync(p => p.Id == r.ProfessionId && p.IsActive, ct))
            throw new ValidationFailedException(nameof(r.ProfessionId), "Profession does not exist.");

        var user = await db.Users.FirstAsync(u => u.Id == profile.UserId, ct);
        user.FirstName = r.FirstName.Trim();
        user.LastName = r.LastName.Trim();

        profile.Headline = r.Headline?.Trim();
        profile.Summary = r.Summary?.Trim();
        profile.ProfessionId = r.ProfessionId;
        profile.Country = r.Country?.Trim();
        profile.City = r.City?.Trim();
        profile.EducationLevel = r.EducationLevel;
        profile.ExperienceYears = r.ExperienceYears;
        profile.ExpectedSalary = r.ExpectedSalary;
        profile.SalaryCurrency = r.SalaryCurrency?.ToUpperInvariant();
        profile.OpenToWork = r.OpenToWork;
        profile.Phone = r.Phone?.Trim();
        profile.GitHubUrl = r.GitHubUrl?.Trim();
        profile.LinkedInUrl = r.LinkedInUrl?.Trim();

        audit.Log("candidate.profile_updated", nameof(CandidateProfile), profile.Id);
        await db.SaveChangesAsync(ct);
        return await CandidateProfileMapper.LoadAsync(db, profile.Id, ct);
    }

    public async Task<CandidateProfileDto> UpdateVisibilityAsync(UpdateVisibilityRequest r, CancellationToken ct)
    {
        var profile = await profiles.GetCandidateAsync(ct);
        profile.Visibility = r.Visibility;
        profile.ShowContacts = r.ShowContacts;
        audit.Log("candidate.visibility_changed", nameof(CandidateProfile), profile.Id, $"{r.Visibility}, contacts={r.ShowContacts}");
        await db.SaveChangesAsync(ct);
        return await CandidateProfileMapper.LoadAsync(db, profile.Id, ct);
    }

    // ---- Experience ----

    public async Task<ExperienceDto> AddExperienceAsync(ExperienceRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = new CandidateExperience { CandidateProfileId = profileId };
        Apply(entity, r);
        db.CandidateExperiences.Add(entity);
        await db.SaveChangesAsync(ct);
        return CandidateProfileMapper.ToDto(entity);
    }

    public async Task<ExperienceDto> UpdateExperienceAsync(Guid id, ExperienceRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = await db.CandidateExperiences.FirstOrDefaultAsync(e => e.Id == id && e.CandidateProfileId == profileId, ct)
                     ?? throw new NotFoundException("Experience", id);
        Apply(entity, r);
        await db.SaveChangesAsync(ct);
        return CandidateProfileMapper.ToDto(entity);
    }

    public async Task DeleteExperienceAsync(Guid id, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = await db.CandidateExperiences.FirstOrDefaultAsync(e => e.Id == id && e.CandidateProfileId == profileId, ct)
                     ?? throw new NotFoundException("Experience", id);
        db.CandidateExperiences.Remove(entity);
        await db.SaveChangesAsync(ct);
    }

    private static void Apply(CandidateExperience e, ExperienceRequest r)
    {
        e.CompanyName = r.CompanyName.Trim();
        e.Position = r.Position.Trim();
        e.StartDate = r.StartDate;
        e.EndDate = r.EndDate;
        e.Description = r.Description?.Trim();
    }

    // ---- Education ----

    public async Task<EducationDto> AddEducationAsync(EducationRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = new CandidateEducation { CandidateProfileId = profileId };
        Apply(entity, r);
        db.CandidateEducations.Add(entity);
        await db.SaveChangesAsync(ct);
        return CandidateProfileMapper.ToDto(entity);
    }

    public async Task<EducationDto> UpdateEducationAsync(Guid id, EducationRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = await db.CandidateEducations.FirstOrDefaultAsync(e => e.Id == id && e.CandidateProfileId == profileId, ct)
                     ?? throw new NotFoundException("Education", id);
        Apply(entity, r);
        await db.SaveChangesAsync(ct);
        return CandidateProfileMapper.ToDto(entity);
    }

    public async Task DeleteEducationAsync(Guid id, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = await db.CandidateEducations.FirstOrDefaultAsync(e => e.Id == id && e.CandidateProfileId == profileId, ct)
                     ?? throw new NotFoundException("Education", id);
        db.CandidateEducations.Remove(entity);
        await db.SaveChangesAsync(ct);
    }

    private static void Apply(CandidateEducation e, EducationRequest r)
    {
        e.Institution = r.Institution.Trim();
        e.Level = r.Level;
        e.FieldOfStudy = r.FieldOfStudy?.Trim();
        e.StartYear = r.StartYear;
        e.EndYear = r.EndYear;
    }

    // ---- Skills ----

    public async Task<IReadOnlyList<CandidateSkillDto>> GetSkillsAsync(bool verifiedOnly, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var query = db.CandidateSkills.Where(s => s.CandidateProfileId == profileId);
        if (verifiedOnly) query = query.Where(s => s.VerifiedLevel != null);
        return await query.OrderBy(s => s.Skill.Name).Select(CandidateProfileMapper.SkillProjection).ToListAsync(ct);
    }

    public async Task<CandidateSkillDto> AddSkillAsync(AddCandidateSkillRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        if (!await db.Skills.AnyAsync(s => s.Id == r.SkillId && s.IsActive, ct))
            throw new NotFoundException("Skill", r.SkillId);
        if (await db.CandidateSkills.AnyAsync(s => s.CandidateProfileId == profileId && s.SkillId == r.SkillId, ct))
            throw new ConflictException("Skill is already added to your profile.");

        db.CandidateSkills.Add(new CandidateSkill
        {
            CandidateProfileId = profileId,
            SkillId = r.SkillId,
            DeclaredLevel = r.DeclaredLevel,
            YearsOfExperience = r.YearsOfExperience
        });
        await db.SaveChangesAsync(ct);
        return await LoadSkillAsync(profileId, r.SkillId, ct);
    }

    public async Task<CandidateSkillDto> UpdateSkillAsync(Guid skillId, UpdateCandidateSkillRequest r, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = await db.CandidateSkills.FirstOrDefaultAsync(s => s.CandidateProfileId == profileId && s.SkillId == skillId, ct)
                     ?? throw new NotFoundException("Candidate skill", skillId);
        // Подтверждённые поля (VerifiedLevel/Score) здесь изменить нельзя — только самооценку.
        entity.DeclaredLevel = r.DeclaredLevel;
        entity.YearsOfExperience = r.YearsOfExperience;
        await db.SaveChangesAsync(ct);
        return await LoadSkillAsync(profileId, skillId, ct);
    }

    public async Task RemoveSkillAsync(Guid skillId, CancellationToken ct)
    {
        var profileId = await profiles.GetCandidateIdAsync(ct);
        var entity = await db.CandidateSkills.FirstOrDefaultAsync(s => s.CandidateProfileId == profileId && s.SkillId == skillId, ct)
                     ?? throw new NotFoundException("Candidate skill", skillId);
        if (entity.IsVerified)
            throw new BusinessRuleException("A verified skill cannot be removed from the profile.");
        db.CandidateSkills.Remove(entity);
        await db.SaveChangesAsync(ct);
    }

    private Task<CandidateSkillDto> LoadSkillAsync(Guid profileId, Guid skillId, CancellationToken ct) =>
        db.CandidateSkills.Where(s => s.CandidateProfileId == profileId && s.SkillId == skillId)
            .Select(CandidateProfileMapper.SkillProjection).FirstAsync(ct);
}
