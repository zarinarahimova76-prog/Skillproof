using System.Net;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Companies;
using SkillProof.Application.Features.Search;
using SkillProof.Application.Features.Users;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class AuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    [Fact]
    public async Task OnlyAdminCanUseAdminEndpoints()
    {
        var candidate = await _s.RegisterCandidateAsync();
        var employer = await _s.RegisterEmployerAsync();
        var evaluator = await _s.CreateEvaluatorAsync();
        foreach (var user in new[] { candidate, employer, evaluator })
        {
            await (await user.Client.GetV("admin/users")).Expect(HttpStatusCode.Forbidden);
            await (await user.Client.GetV("admin/stats")).Expect(HttpStatusCode.Forbidden);
            await (await user.Client.GetV("admin/audit-logs")).Expect(HttpStatusCode.Forbidden);
        }
        var admin = await _s.AdminAsync();
        await (await admin.Client.GetV("admin/users")).Expect<PagedResult<UserDto>>();
    }

    [Fact]
    public async Task RolesAreEnforcedOnBusinessEndpoints()
    {
        var candidate = await _s.RegisterCandidateAsync();
        var employer = await _s.RegisterEmployerAsync();

        await (await candidate.Client.GetV("candidates")).Expect(HttpStatusCode.Forbidden);       // поиск — только работодатели
        await (await employer.Client.GetV("candidates/me")).Expect(HttpStatusCode.Forbidden);     // профиль кандидата — только кандидаты
        await (await candidate.Client.GetV("employers/me")).Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PostJson("companies", new CompanyRequest("X", null, null, null, null, null))).Expect(HttpStatusCode.Forbidden);
        await (await employer.Client.GetV("assignments/mine")).Expect(HttpStatusCode.Forbidden);
        await (await employer.Client.GetV("submissions/review-queue")).Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PostJson("skills", new SkillProof.Application.Features.Catalog.SkillRequest("S", null, Guid.NewGuid())))
            .Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PostJson("tasks", new object())).Expect(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminCanCreateEvaluatorAndDeactivateUsers()
    {
        var admin = await _s.AdminAsync();
        var candidate = await _s.RegisterCandidateAsync();

        var dto = await (await admin.Client.PutJson($"admin/users/{candidate.UserId}/active", new SetUserActiveRequest(false))).Expect<UserDto>();
        Assert.False(dto.IsActive);

        // Деактивированный пользователь не может войти, а его refresh-токены отозваны.
        await (await _s.Anonymous().PostJson("auth/login", new SkillProof.Application.Features.Auth.LoginRequest(candidate.Email, Scenario.Password)))
            .Expect(HttpStatusCode.Unauthorized);
        await (await _s.Anonymous().PostJson("auth/refresh", new SkillProof.Application.Features.Auth.RefreshRequest(candidate.Tokens.RefreshToken)))
            .Expect(HttpStatusCode.Unauthorized);

        await (await admin.Client.PutJson($"admin/users/{candidate.UserId}/active", new SetUserActiveRequest(true))).Expect<UserDto>();
        await _s.LoginAsync(candidate.Email, Scenario.Password);
    }

    [Fact]
    public async Task AdminCannotDeactivateSelf()
    {
        var admin = await _s.AdminAsync();
        await (await admin.Client.PutJson($"admin/users/{admin.UserId}/active", new SetUserActiveRequest(false))).Expect(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task AdminCanFilterUsersByRoleAndSeeAuditLogAndStats()
    {
        var admin = await _s.AdminAsync();
        await _s.CreateEvaluatorAsync();

        var evaluators = await (await admin.Client.GetV("admin/users?role=Evaluator&pageSize=100")).Expect<PagedResult<UserDto>>();
        Assert.NotEmpty(evaluators.Items);
        Assert.All(evaluators.Items, u => Assert.Contains("Evaluator", u.Roles));

        var logs = await (await admin.Client.GetV("admin/audit-logs?action=user.staff_created")).Expect<PagedResult<AuditLogDto>>();
        Assert.NotEmpty(logs.Items);

        var stats = await (await admin.Client.GetV("admin/stats")).Expect<PlatformStatsDto>();
        Assert.True(stats.Users >= 2);
        Assert.True(stats.Evaluators >= 1);
    }

    [Fact]
    public async Task OnlyAdminCanCreateStaffWithAllowedRoles()
    {
        var admin = await _s.AdminAsync();
        var bad = await admin.Client.PostJson("admin/users", new CreateStaffUserRequest($"s-{Guid.NewGuid():N}@test.com", Scenario.Password, "A", "B", "Candidate"));
        await bad.Problem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ListEndpointsCapPageSize()
    {
        var admin = await _s.AdminAsync();
        var page = await (await admin.Client.GetV("admin/users?pageSize=1000&page=0")).Expect<PagedResult<UserDto>>();
        Assert.Equal(100, page.PageSize);
        Assert.Equal(1, page.Page);
    }
}
