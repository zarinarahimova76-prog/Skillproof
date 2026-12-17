using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Favorites;
using SkillProof.Application.Features.Profiles;
using SkillProof.Application.Features.Search;
using SkillProof.Domain.Common;

namespace SkillProof.Api.Controllers;

/// <summary>Профиль кандидата: данные, видимость, опыт, образование, навыки.</summary>
[Route($"{Base}/candidates/me"), Authorize(Roles = Roles.Candidate)]
public sealed class CandidateProfileController(ICandidateProfileService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CandidateProfileDto>> Get(CancellationToken ct) => await service.GetMineAsync(ct);

    [HttpPut]
    public async Task<ActionResult<CandidateProfileDto>> Update(UpdateCandidateProfileRequest request, CancellationToken ct) =>
        await service.UpdateMineAsync(request, ct);

    [HttpPut("visibility")]
    public async Task<ActionResult<CandidateProfileDto>> UpdateVisibility(UpdateVisibilityRequest request, CancellationToken ct) =>
        await service.UpdateVisibilityAsync(request, ct);

    [HttpPost("experiences")]
    public async Task<ActionResult<ExperienceDto>> AddExperience(ExperienceRequest request, CancellationToken ct) =>
        Created201(await service.AddExperienceAsync(request, ct));

    [HttpPut("experiences/{id:guid}")]
    public async Task<ActionResult<ExperienceDto>> UpdateExperience(Guid id, ExperienceRequest request, CancellationToken ct) =>
        await service.UpdateExperienceAsync(id, request, ct);

    [HttpDelete("experiences/{id:guid}")]
    public async Task<IActionResult> DeleteExperience(Guid id, CancellationToken ct)
    {
        await service.DeleteExperienceAsync(id, ct);
        return NoContent();
    }

    [HttpPost("educations")]
    public async Task<ActionResult<EducationDto>> AddEducation(EducationRequest request, CancellationToken ct) =>
        Created201(await service.AddEducationAsync(request, ct));

    [HttpPut("educations/{id:guid}")]
    public async Task<ActionResult<EducationDto>> UpdateEducation(Guid id, EducationRequest request, CancellationToken ct) =>
        await service.UpdateEducationAsync(id, request, ct);

    [HttpDelete("educations/{id:guid}")]
    public async Task<IActionResult> DeleteEducation(Guid id, CancellationToken ct)
    {
        await service.DeleteEducationAsync(id, ct);
        return NoContent();
    }

    [HttpGet("skills")]
    public async Task<ActionResult<IReadOnlyList<CandidateSkillDto>>> Skills([FromQuery] bool verifiedOnly, CancellationToken ct) =>
        Ok(await service.GetSkillsAsync(verifiedOnly, ct));

    /// <summary>Подтверждённые навыки (только результат завершённых проверок).</summary>
    [HttpGet("verified-skills")]
    public async Task<ActionResult<IReadOnlyList<CandidateSkillDto>>> VerifiedSkills(CancellationToken ct) =>
        Ok(await service.GetSkillsAsync(true, ct));

    [HttpPost("skills")]
    public async Task<ActionResult<CandidateSkillDto>> AddSkill(AddCandidateSkillRequest request, CancellationToken ct) =>
        Created201(await service.AddSkillAsync(request, ct));

    [HttpPut("skills/{skillId:guid}")]
    public async Task<ActionResult<CandidateSkillDto>> UpdateSkill(Guid skillId, UpdateCandidateSkillRequest request, CancellationToken ct) =>
        await service.UpdateSkillAsync(skillId, request, ct);

    [HttpDelete("skills/{skillId:guid}")]
    public async Task<IActionResult> RemoveSkill(Guid skillId, CancellationToken ct)
    {
        await service.RemoveSkillAsync(skillId, ct);
        return NoContent();
    }
}

/// <summary>Профиль работодателя.</summary>
[Route($"{Base}/employers/me"), Authorize(Roles = Roles.Employer)]
public sealed class EmployerProfileController(IEmployerProfileService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<EmployerProfileDto>> Get(CancellationToken ct) => await service.GetMineAsync(ct);

    [HttpPut]
    public async Task<ActionResult<EmployerProfileDto>> Update(UpdateEmployerProfileRequest request, CancellationToken ct) =>
        await service.UpdateMineAsync(request, ct);
}

/// <summary>Поиск кандидатов для работодателей.</summary>
[Route($"{Base}/candidates"), Authorize(Roles = Roles.EmployerOrAdmin)]
public sealed class CandidateSearchController(ICandidateSearchService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CandidateSearchItemDto>>> Search([FromQuery] CandidateSearchQuery query, CancellationToken ct) =>
        await service.SearchAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CandidateDetailDto>> Get(Guid id, CancellationToken ct) => await service.GetAsync(id, ct);
}

/// <summary>Избранные кандидаты работодателя.</summary>
[Route($"{Base}/favorites"), Authorize(Roles = Roles.Employer)]
public sealed class FavoritesController(IFavoriteService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<FavoriteDto>>> Get([FromQuery] PagedQuery query, CancellationToken ct) =>
        await service.GetAsync(query, ct);

    [HttpPost("{candidateProfileId:guid}")]
    public async Task<ActionResult<FavoriteDto>> Add(Guid candidateProfileId, FavoriteNoteRequest request, CancellationToken ct) =>
        Created201(await service.AddAsync(candidateProfileId, request, ct));

    [HttpPut("{candidateProfileId:guid}")]
    public async Task<ActionResult<FavoriteDto>> UpdateNote(Guid candidateProfileId, FavoriteNoteRequest request, CancellationToken ct) =>
        await service.UpdateNoteAsync(candidateProfileId, request, ct);

    [HttpDelete("{candidateProfileId:guid}")]
    public async Task<IActionResult> Remove(Guid candidateProfileId, CancellationToken ct)
    {
        await service.RemoveAsync(candidateProfileId, ct);
        return NoContent();
    }
}
