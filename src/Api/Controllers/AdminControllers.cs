using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Users;
using SkillProof.Domain.Common;

namespace SkillProof.Api.Controllers;

/// <summary>Администрирование пользователей, журнал аудита и статистика платформы.</summary>
[Route($"{Base}/admin"), Authorize(Roles = Roles.Admin)]
public sealed class AdminController(IUserAdminService admin) : ApiControllerBase
{
    [HttpGet("users")]
    public async Task<ActionResult<PagedResult<UserDto>>> Users([FromQuery] UserSearchQuery query, CancellationToken ct) =>
        await admin.SearchAsync(query, ct);

    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<UserDto>> GetUser(Guid id, CancellationToken ct) => await admin.GetAsync(id, ct);

    /// <summary>Создаёт учётную запись проверяющего (Evaluator) или администратора.</summary>
    [HttpPost("users")]
    public async Task<ActionResult<UserDto>> CreateStaff(CreateStaffUserRequest request, CancellationToken ct)
    {
        var user = await admin.CreateStaffAsync(request, ct);
        return CreatedAtAction(nameof(GetUser), new { id = user.Id }, user);
    }

    [HttpPut("users/{id:guid}/active")]
    public async Task<ActionResult<UserDto>> SetActive(Guid id, SetUserActiveRequest request, CancellationToken ct) =>
        await admin.SetActiveAsync(id, request, ct);

    [HttpGet("audit-logs")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> AuditLogs([FromQuery] AuditLogQuery query, CancellationToken ct) =>
        await admin.GetAuditLogsAsync(query, ct);

    [HttpGet("stats")]
    public async Task<ActionResult<PlatformStatsDto>> Stats(CancellationToken ct) => await admin.GetStatsAsync(ct);
}
