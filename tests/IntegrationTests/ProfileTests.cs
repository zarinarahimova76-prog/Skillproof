using System.Net;
using System.Text;
using SkillProof.Application.Features.Catalog;
using SkillProof.Application.Features.Companies;
using SkillProof.Application.Features.Profiles;
using SkillProof.Domain.Enums;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class ProfileTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    private static UpdateCandidateProfileRequest Update(Guid? professionId = null) => new(
        "Anna", "Smith", "Backend developer", "Five years in .NET", professionId, "Germany", "Berlin",
        EducationLevel.Master, 5, 4000, "eur", true, "+49 170 1234567", "https://github.com/anna", "https://linkedin.com/in/anna");

    [Fact]
    public async Task CandidateCanEditProfile()
    {
        var user = await _s.RegisterCandidateAsync();
        var profession = await _s.CreateProfessionAsync();

        var updated = await (await user.Client.PutJson("candidates/me", Update(profession.Id))).Expect<CandidateProfileDto>();
        Assert.Equal("Smith", updated.LastName);
        Assert.Equal(profession.Name, updated.ProfessionName);
        Assert.Equal("EUR", updated.SalaryCurrency);
        Assert.Equal(ProfileVisibility.Private, updated.Visibility); // по умолчанию профиль приватный

        var read = await (await user.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Equal("Backend developer", read.Headline);
    }

    [Fact]
    public async Task ProfileUpdateRejectsUnknownProfessionAndBadUrl()
    {
        var user = await _s.RegisterCandidateAsync();
        await (await user.Client.PutJson("candidates/me", Update(Guid.NewGuid()))).Problem(HttpStatusCode.BadRequest);
        await (await user.Client.PutJson("candidates/me", Update() with { GitHubUrl = "javascript:alert(1)" })).Problem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MassAssignmentOfVerifiedScoreAndVisibilityIsIgnored()
    {
        var user = await _s.RegisterCandidateAsync();
        const string body = """
            {"firstName":"A","lastName":"B","educationLevel":"Bachelor","experienceYears":1,"openToWork":true,
             "verifiedScore":100,"verifiedSkillsCount":50,"visibility":"Public","userId":"00000000-0000-0000-0000-000000000001","id":"00000000-0000-0000-0000-000000000002"}
            """;
        var response = await user.Client.PutAsync(HttpExtensions.V + "candidates/me", new StringContent(body, Encoding.UTF8, "application/json"));
        var profile = await response.Expect<CandidateProfileDto>();

        Assert.Equal(0, profile.VerifiedScore);
        Assert.Equal(0, profile.VerifiedSkillsCount);
        Assert.Equal(ProfileVisibility.Private, profile.Visibility);
        Assert.Equal(user.UserId, profile.UserId);
        Assert.Equal(user.CandidateProfileId, profile.Id);
    }

    [Fact]
    public async Task VisibilityCanBeChangedByOwner()
    {
        var user = await _s.RegisterCandidateAsync();
        var p = await (await user.Client.PutJson("candidates/me/visibility", new UpdateVisibilityRequest(ProfileVisibility.Public, true))).Expect<CandidateProfileDto>();
        Assert.Equal(ProfileVisibility.Public, p.Visibility);
        Assert.True(p.ShowContacts);
    }

    [Fact]
    public async Task ExperienceAndEducationCrud()
    {
        var user = await _s.RegisterCandidateAsync();
        var exp = await (await user.Client.PostJson("candidates/me/experiences",
            new ExperienceRequest("Acme", "Developer", new DateOnly(2020, 1, 1), null, "Work"))).Expect<ExperienceDto>(HttpStatusCode.Created);
        var edu = await (await user.Client.PostJson("candidates/me/educations",
            new EducationRequest("MIT", EducationLevel.Bachelor, "CS", 2015, 2019))).Expect<EducationDto>(HttpStatusCode.Created);

        var changed = await (await user.Client.PutJson($"candidates/me/experiences/{exp.Id}",
            new ExperienceRequest("Acme", "Senior Developer", new DateOnly(2020, 1, 1), new DateOnly(2024, 1, 1), null))).Expect<ExperienceDto>();
        Assert.Equal("Senior Developer", changed.Position);

        var profile = await (await user.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Single(profile.Experiences);
        Assert.Single(profile.Educations);

        await (await user.Client.DeleteV($"candidates/me/experiences/{exp.Id}")).Expect(HttpStatusCode.NoContent);
        await (await user.Client.DeleteV($"candidates/me/educations/{edu.Id}")).Expect(HttpStatusCode.NoContent);
        profile = await (await user.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Empty(profile.Experiences);
    }

    [Fact]
    public async Task CandidateCannotTouchSomeoneElsesExperience()
    {
        var owner = await _s.RegisterCandidateAsync();
        var intruder = await _s.RegisterCandidateAsync();
        var exp = await (await owner.Client.PostJson("candidates/me/experiences",
            new ExperienceRequest("Acme", "Dev", new DateOnly(2020, 1, 1), null, null))).Expect<ExperienceDto>(HttpStatusCode.Created);

        await (await intruder.Client.PutJson($"candidates/me/experiences/{exp.Id}",
            new ExperienceRequest("Evil", "Hacker", new DateOnly(2020, 1, 1), null, null))).Expect(HttpStatusCode.NotFound);
        await (await intruder.Client.DeleteV($"candidates/me/experiences/{exp.Id}")).Expect(HttpStatusCode.NotFound);

        var still = await (await owner.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Equal("Acme", still.Experiences.Single().CompanyName);
    }

    [Fact]
    public async Task CandidateSkillsAreSelfDeclaredUntilVerified()
    {
        var user = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();

        var added = await (await user.Client.PostJson("candidates/me/skills", new AddCandidateSkillRequest(skill.Id, SkillLevel.Advanced, 4)))
            .Expect<CandidateSkillDto>(HttpStatusCode.Created);
        Assert.False(added.IsVerified);                 // самооценка не даёт подтверждения
        Assert.Null(added.VerifiedLevel);
        Assert.Equal(SkillLevel.Advanced, added.DeclaredLevel);

        await (await user.Client.PostJson("candidates/me/skills", new AddCandidateSkillRequest(skill.Id, null, null))).Expect(HttpStatusCode.Conflict);
        await (await user.Client.PostJson("candidates/me/skills", new AddCandidateSkillRequest(Guid.NewGuid(), null, null))).Expect(HttpStatusCode.NotFound);

        var verified = await (await user.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>();
        Assert.Empty(verified);

        var updated = await (await user.Client.PutJson($"candidates/me/skills/{skill.Id}", new UpdateCandidateSkillRequest(SkillLevel.Beginner, 1))).Expect<CandidateSkillDto>();
        Assert.Equal(SkillLevel.Beginner, updated.DeclaredLevel);

        await (await user.Client.DeleteV($"candidates/me/skills/{skill.Id}")).Expect(HttpStatusCode.NoContent);
        Assert.Empty(await (await user.Client.GetV("candidates/me/skills")).Expect<List<CandidateSkillDto>>());
    }

    [Fact]
    public async Task EmployerProfileAndCompanyManagement()
    {
        var owner = await _s.RegisterEmployerAsync();
        var profile = await (await owner.Client.PutJson("employers/me", new UpdateEmployerProfileRequest("Olga", "Boss", "CTO", "+1 555 0100"))).Expect<EmployerProfileDto>();
        Assert.Equal("CTO", profile.PositionTitle);

        var company = await (await owner.Client.PostJson("companies",
            new CompanyRequest("Acme Corp", "We build", "https://acme.example", "IT", "Berlin", 50))).Expect<CompanyDto>(HttpStatusCode.Created);
        Assert.False(company.IsVerified);

        var mine = await (await owner.Client.GetV("employers/me")).Expect<EmployerProfileDto>();
        Assert.Contains(mine.Companies, c => c.CompanyId == company.Id && c.Role == CompanyMemberRole.Owner);

        // Посторонний работодатель не может менять чужую компанию и смотреть участников.
        var stranger = await _s.RegisterEmployerAsync();
        await (await stranger.Client.PutJson($"companies/{company.Id}", new CompanyRequest("Hacked", null, null, null, null, null))).Expect(HttpStatusCode.Forbidden);
        await (await stranger.Client.GetV($"companies/{company.Id}/members")).Expect(HttpStatusCode.Forbidden);
        await (await stranger.Client.PostJson($"companies/{company.Id}/members", new AddCompanyMemberRequest(stranger.Email, CompanyMemberRole.Manager))).Expect(HttpStatusCode.Forbidden);

        // Владелец добавляет менеджера, тот может редактировать, но не управлять составом.
        await (await owner.Client.PostJson($"companies/{company.Id}/members", new AddCompanyMemberRequest(stranger.Email, CompanyMemberRole.Manager)))
            .Expect<CompanyMemberDto>(HttpStatusCode.Created);
        await (await owner.Client.PostJson($"companies/{company.Id}/members", new AddCompanyMemberRequest(stranger.Email, CompanyMemberRole.Manager))).Expect(HttpStatusCode.Conflict);
        var updated = await (await stranger.Client.PutJson($"companies/{company.Id}", new CompanyRequest("Acme Corp 2", null, null, null, null, null))).Expect<CompanyDto>();
        Assert.Equal("Acme Corp 2", updated.Name);
        await (await stranger.Client.PostJson($"companies/{company.Id}/members", new AddCompanyMemberRequest(owner.Email, CompanyMemberRole.Recruiter))).Expect(HttpStatusCode.Forbidden);

        // Владельца удалить нельзя, менеджера — можно.
        await (await owner.Client.DeleteV($"companies/{company.Id}/members/{owner.UserId}")).Expect(HttpStatusCode.UnprocessableEntity);
        await (await owner.Client.DeleteV($"companies/{company.Id}/members/{stranger.UserId}")).Expect(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task OnlyEmployersCanJoinCompaniesAndOnlyAdminVerifiesThem()
    {
        var owner = await _s.RegisterEmployerAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var company = await (await owner.Client.PostJson("companies", new CompanyRequest("Verified Inc", null, null, null, null, null))).Expect<CompanyDto>(HttpStatusCode.Created);

        await (await owner.Client.PostJson($"companies/{company.Id}/members", new AddCompanyMemberRequest(candidate.Email, CompanyMemberRole.Recruiter))).Expect(HttpStatusCode.UnprocessableEntity);
        await (await owner.Client.PutJson($"companies/{company.Id}/verification", new SetCompanyVerifiedRequest(true))).Expect(HttpStatusCode.Forbidden);

        var admin = await _s.AdminAsync();
        var verified = await (await admin.Client.PutJson($"companies/{company.Id}/verification", new SetCompanyVerifiedRequest(true))).Expect<CompanyDto>();
        Assert.True(verified.IsVerified);
    }

    [Fact]
    public async Task SkillCatalogAdministration()
    {
        var admin = await _s.AdminAsync();
        var user = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync(Scenario.Unique("Docker"));

        await (await admin.Client.PostJson("skills", new SkillRequest(skill.Name.ToUpper(), null, skill.CategoryId))).Expect(HttpStatusCode.Conflict);
        await (await admin.Client.PostJson("skills", new SkillRequest("X", null, Guid.NewGuid()))).Problem(HttpStatusCode.BadRequest);

        var found = await (await user.Client.GetV($"skills?search={skill.Name[..6]}&categoryId={skill.CategoryId}")).Expect<SkillProof.Application.Common.Models.PagedResult<SkillDto>>();
        Assert.Contains(found.Items, s => s.Id == skill.Id);

        // Используемый навык при удалении деактивируется и пропадает из каталога.
        await (await user.Client.PostJson("candidates/me/skills", new AddCandidateSkillRequest(skill.Id, null, null))).Expect<CandidateSkillDto>(HttpStatusCode.Created);
        await (await admin.Client.DeleteV($"skills/{skill.Id}")).Expect(HttpStatusCode.NoContent);
        var after = await (await user.Client.GetV($"skills?categoryId={skill.CategoryId}")).Expect<SkillProof.Application.Common.Models.PagedResult<SkillDto>>();
        Assert.DoesNotContain(after.Items, s => s.Id == skill.Id);

        // Категория с навыками не удаляется.
        await (await admin.Client.DeleteV($"skill-categories/{skill.CategoryId}")).Expect(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ProfessionSkillsCanBeAssigned()
    {
        var admin = await _s.AdminAsync();
        var profession = await _s.CreateProfessionAsync();
        var s1 = await _s.CreateSkillAsync();
        var s2 = await _s.CreateSkillAsync();

        var updated = await (await admin.Client.PutJson($"professions/{profession.Id}/skills",
            new SetProfessionSkillsRequest([new ProfessionSkillItem(s1.Id, true), new ProfessionSkillItem(s2.Id, false)]))).Expect<ProfessionDto>();
        Assert.Equal(2, updated.Skills.Count);
        Assert.Contains(updated.Skills, x => x.SkillId == s1.Id && x.IsCore);

        await (await admin.Client.PutJson($"professions/{profession.Id}/skills",
            new SetProfessionSkillsRequest([new ProfessionSkillItem(Guid.NewGuid(), true)]))).Problem(HttpStatusCode.BadRequest);

        var candidate = await _s.RegisterCandidateAsync();
        await (await candidate.Client.PutJson($"professions/{profession.Id}", new ProfessionRequest("Hack", null))).Expect(HttpStatusCode.Forbidden);
    }
}
