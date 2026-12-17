namespace SkillProof.Application.Features.Profiles;

public interface ICandidateProfileService
{
    Task<CandidateProfileDto> GetMineAsync(CancellationToken ct);
    Task<CandidateProfileDto> UpdateMineAsync(UpdateCandidateProfileRequest request, CancellationToken ct);
    Task<CandidateProfileDto> UpdateVisibilityAsync(UpdateVisibilityRequest request, CancellationToken ct);

    Task<ExperienceDto> AddExperienceAsync(ExperienceRequest request, CancellationToken ct);
    Task<ExperienceDto> UpdateExperienceAsync(Guid id, ExperienceRequest request, CancellationToken ct);
    Task DeleteExperienceAsync(Guid id, CancellationToken ct);

    Task<EducationDto> AddEducationAsync(EducationRequest request, CancellationToken ct);
    Task<EducationDto> UpdateEducationAsync(Guid id, EducationRequest request, CancellationToken ct);
    Task DeleteEducationAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<CandidateSkillDto>> GetSkillsAsync(bool verifiedOnly, CancellationToken ct);
    Task<CandidateSkillDto> AddSkillAsync(AddCandidateSkillRequest request, CancellationToken ct);
    Task<CandidateSkillDto> UpdateSkillAsync(Guid skillId, UpdateCandidateSkillRequest request, CancellationToken ct);
    Task RemoveSkillAsync(Guid skillId, CancellationToken ct);
}

public interface IEmployerProfileService
{
    Task<EmployerProfileDto> GetMineAsync(CancellationToken ct);
    Task<EmployerProfileDto> UpdateMineAsync(UpdateEmployerProfileRequest request, CancellationToken ct);
}
