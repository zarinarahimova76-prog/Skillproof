using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Catalog;
using SkillProof.Application.Features.Companies;
using SkillProof.Domain.Common;

namespace SkillProof.Api.Controllers;

[Route($"{Base}/skill-categories")]
public sealed class SkillCategoriesController(ISkillCatalogService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SkillCategoryDto>>> Get(CancellationToken ct) => Ok(await service.GetCategoriesAsync(ct));

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<SkillCategoryDto>> Create(SkillCategoryRequest request, CancellationToken ct) =>
        Created201(await service.CreateCategoryAsync(request, ct));

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<SkillCategoryDto>> Update(Guid id, SkillCategoryRequest request, CancellationToken ct) =>
        await service.UpdateCategoryAsync(id, request, ct);

    [HttpDelete("{id:guid}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteCategoryAsync(id, ct);
        return NoContent();
    }
}

[Route($"{Base}/skills")]
public sealed class SkillsController(ISkillCatalogService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SkillDto>>> Search([FromQuery] SkillSearchQuery query, CancellationToken ct) =>
        await service.SearchSkillsAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SkillDto>> Get(Guid id, CancellationToken ct) => await service.GetSkillAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<SkillDto>> Create(SkillRequest request, CancellationToken ct)
    {
        var skill = await service.CreateSkillAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = skill.Id }, skill);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<SkillDto>> Update(Guid id, SkillRequest request, CancellationToken ct) =>
        await service.UpdateSkillAsync(id, request, ct);

    /// <summary>Удаляет навык, а если он уже используется — деактивирует.</summary>
    [HttpDelete("{id:guid}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteSkillAsync(id, ct);
        return NoContent();
    }
}

[Route($"{Base}/professions")]
public sealed class ProfessionsController(IProfessionService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProfessionDto>>> GetAll([FromQuery] bool includeInactive, CancellationToken ct) =>
        Ok(await service.GetAllAsync(includeInactive, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProfessionDto>> Get(Guid id, CancellationToken ct) => await service.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<ProfessionDto>> Create(ProfessionRequest request, CancellationToken ct)
    {
        var p = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = p.Id }, p);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<ProfessionDto>> Update(Guid id, ProfessionRequest request, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct);

    [HttpPut("{id:guid}/skills"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<ProfessionDto>> SetSkills(Guid id, SetProfessionSkillsRequest request, CancellationToken ct) =>
        await service.SetSkillsAsync(id, request, ct);

    [HttpDelete("{id:guid}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}

[Route($"{Base}/companies")]
public sealed class CompaniesController(ICompanyService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CompanyDto>>> Search([FromQuery] CompanySearchQuery query, CancellationToken ct) =>
        await service.SearchAsync(query, ct);

    [HttpGet("mine"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<CompanyDto>>> Mine(CancellationToken ct) => Ok(await service.GetMineAsync(ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CompanyDto>> Get(Guid id, CancellationToken ct) => await service.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.Employer)]
    public async Task<ActionResult<CompanyDto>> Create(CompanyRequest request, CancellationToken ct)
    {
        var company = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = company.Id }, company);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<CompanyDto>> Update(Guid id, CompanyRequest request, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct);

    [HttpGet("{id:guid}/members"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<CompanyMemberDto>>> Members(Guid id, CancellationToken ct) =>
        Ok(await service.GetMembersAsync(id, ct));

    [HttpPost("{id:guid}/members"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<CompanyMemberDto>> AddMember(Guid id, AddCompanyMemberRequest request, CancellationToken ct) =>
        Created201(await service.AddMemberAsync(id, request, ct));

    [HttpDelete("{id:guid}/members/{userId:guid}"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid userId, CancellationToken ct)
    {
        await service.RemoveMemberAsync(id, userId, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/verification"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CompanyDto>> SetVerified(Guid id, SetCompanyVerifiedRequest request, CancellationToken ct) =>
        await service.SetVerifiedAsync(id, request, ct);
}
