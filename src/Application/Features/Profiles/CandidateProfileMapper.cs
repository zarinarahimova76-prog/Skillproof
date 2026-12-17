using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Domain.Entities;

namespace SkillProof.Application.Features.Profiles;

internal static class CandidateProfileMapper
{
    public static readonly Expression<Func<CandidateSkill, CandidateSkillDto>> SkillProjection = s => new CandidateSkillDto(
        s.SkillId, s.Skill.Name, s.Skill.Category.Name, s.DeclaredLevel, s.YearsOfExperience,
        s.VerifiedLevel != null, s.VerifiedLevel, s.VerifiedScore, s.VerifiedTasksCount, s.VerifiedAt);

    public static ExperienceDto ToDto(CandidateExperience e) =>
        new(e.Id, e.CompanyName, e.Position, e.StartDate, e.EndDate, e.Description);

    public static EducationDto ToDto(CandidateEducation e) =>
        new(e.Id, e.Institution, e.Level, e.FieldOfStudy, e.StartYear, e.EndYear);

    public static async Task<CandidateProfileDto> LoadAsync(IAppDbContext db, Guid profileId, CancellationToken ct)
    {
        var p = await db.CandidateProfiles.AsNoTracking()
                    .Include(x => x.User).Include(x => x.Profession)
                    .Include(x => x.Experiences).Include(x => x.Educations)
                    .FirstOrDefaultAsync(x => x.Id == profileId, ct)
                ?? throw new NotFoundException("Candidate profile", profileId);

        var skills = await db.CandidateSkills.Where(s => s.CandidateProfileId == profileId)
            .OrderBy(s => s.Skill.Name).Select(SkillProjection).ToListAsync(ct);

        return new CandidateProfileDto(
            p.Id, p.UserId, p.User.FirstName, p.User.LastName, p.User.Email!,
            p.Headline, p.Summary, p.ProfessionId, p.Profession?.Name,
            p.Country, p.City, p.EducationLevel, p.ExperienceYears,
            p.ExpectedSalary, p.SalaryCurrency, p.OpenToWork,
            p.Visibility, p.ShowContacts, p.Phone, p.GitHubUrl, p.LinkedInUrl,
            p.VerifiedScore, p.VerifiedSkillsCount,
            p.Experiences.OrderByDescending(e => e.StartDate).Select(ToDto).ToList(),
            p.Educations.OrderByDescending(e => e.StartYear).Select(ToDto).ToList(),
            skills);
    }
}
