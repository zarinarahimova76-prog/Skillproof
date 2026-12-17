using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Applications;
using SkillProof.Application.Features.Notifications;
using SkillProof.Application.Features.Vacancies;
using SkillProof.Domain.Common;

namespace SkillProof.Api.Controllers;

[Route($"{Base}/vacancies")]
public sealed class VacanciesController(IVacancyService vacancies, IJobApplicationService applications) : ApiControllerBase
{
    /// <summary>Поиск опубликованных вакансий с фильтрами, сортировкой и пагинацией.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<VacancyListItemDto>>> Search([FromQuery] VacancySearchQuery query, CancellationToken ct) =>
        await vacancies.SearchAsync(query, ct);

    /// <summary>Вакансии компаний текущего работодателя (все статусы).</summary>
    [HttpGet("mine"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<PagedResult<VacancyListItemDto>>> Mine([FromQuery] MyVacancyQuery query, CancellationToken ct) =>
        await vacancies.GetMineAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VacancyDto>> Get(Guid id, CancellationToken ct) => await vacancies.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<VacancyDto>> Create(CreateVacancyRequest request, CancellationToken ct)
    {
        var v = await vacancies.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = v.Id }, v);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<VacancyDto>> Update(Guid id, VacancyRequest request, CancellationToken ct) =>
        await vacancies.UpdateAsync(id, request, ct);

    [HttpPost("{id:guid}/publish"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<VacancyDto>> Publish(Guid id, CancellationToken ct) => await vacancies.PublishAsync(id, ct);

    [HttpPost("{id:guid}/close"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<VacancyDto>> Close(Guid id, CancellationToken ct) => await vacancies.CloseAsync(id, ct);

    [HttpPost("{id:guid}/archive"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<VacancyDto>> Archive(Guid id, CancellationToken ct) => await vacancies.ArchiveAsync(id, ct);

    /// <summary>Отклик кандидата на вакансию (повторный отклик запрещён).</summary>
    [HttpPost("{id:guid}/applications"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<ApplicationDto>> Apply(Guid id, ApplyRequest request, CancellationToken ct) =>
        Created201(await applications.ApplyAsync(id, request, ct));

    /// <summary>Отклики на вакансию (для сотрудников компании).</summary>
    [HttpGet("{id:guid}/applications"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<PagedResult<ApplicationDto>>> Applications(Guid id, [FromQuery] VacancyApplicationQuery query, CancellationToken ct) =>
        await applications.GetForVacancyAsync(id, query, ct);
}

[Route($"{Base}/applications")]
public sealed class ApplicationsController(IJobApplicationService service) : ApiControllerBase
{
    [HttpGet("mine"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<PagedResult<ApplicationDto>>> Mine([FromQuery] MyApplicationQuery query, CancellationToken ct) =>
        await service.GetMineAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApplicationDetailDto>> Get(Guid id, CancellationToken ct) => await service.GetDetailAsync(id, ct);

    [HttpPost("{id:guid}/withdraw"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<ApplicationDto>> Withdraw(Guid id, CancellationToken ct) => await service.WithdrawAsync(id, ct);

    [HttpPut("{id:guid}/status"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<ApplicationDto>> UpdateStatus(Guid id, UpdateApplicationStatusRequest request, CancellationToken ct) =>
        await service.UpdateStatusAsync(id, request, ct);
}

[Route($"{Base}/notifications")]
public sealed class NotificationsController(INotificationService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificationDto>>> Get([FromQuery] NotificationQuery query, CancellationToken ct) =>
        await service.GetAsync(query, ct);

    [HttpGet("unread-count")]
    public async Task<ActionResult<object>> UnreadCount(CancellationToken ct) => new { count = await service.GetUnreadCountAsync(ct) };

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await service.MarkReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await service.MarkAllReadAsync(ct);
        return NoContent();
    }
}
