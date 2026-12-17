using System.Net;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Favorites;
using SkillProof.Application.Features.Profiles;
using SkillProof.Application.Features.Search;
using SkillProof.Domain.Enums;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class SearchTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    private static UpdateCandidateProfileRequest Profile(string first, string last, int years, Guid? profession = null, EducationLevel edu = EducationLevel.Bachelor) =>
        new(first, last, "Developer", "Summary", profession, "Germany", "Berlin", edu, years, null, null, true, "+49 111 222", "https://github.com/x", null);

    private async Task<TestUser> CandidateAsync(string last, int years, ProfileVisibility visibility, bool showContacts = false, Guid? profession = null, EducationLevel edu = EducationLevel.Bachelor)
    {
        var c = await _s.RegisterCandidateAsync();
        await (await c.Client.PutJson("candidates/me", Profile("Cand", last, years, profession, edu))).Expect<CandidateProfileDto>();
        await (await c.Client.PutJson("candidates/me/visibility", new UpdateVisibilityRequest(visibility, showContacts))).Expect<CandidateProfileDto>();
        return c;
    }

    private async Task Verify(TestUser candidate, TestUser evaluator, Guid skillId, TaskDifficulty difficulty, double fraction)
    {
        var task = await _s.CreateTaskAsync(evaluator, [skillId], difficulty: difficulty);
        await _s.CompleteTaskAsync(candidate, evaluator, task, fraction);
    }

    [Fact]
    public async Task SearchRespectsVisibilityAndVerificationFilters()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var employer = await _s.RegisterEmployerAsync();
        var skill = await _s.CreateSkillAsync();
        var other = await _s.CreateSkillAsync();
        var profession = await _s.CreateProfessionAsync();

        var strong = await CandidateAsync("Strong", 8, ProfileVisibility.Public, profession: profession.Id, edu: EducationLevel.Master);
        var weak = await CandidateAsync("Weak", 2, ProfileVisibility.EmployersOnly);
        var hidden = await CandidateAsync("Hidden", 9, ProfileVisibility.Private);

        await Verify(strong, evaluator, skill.Id, TaskDifficulty.Hard, 0.9);
        await Verify(strong, evaluator, other.Id, TaskDifficulty.Easy, 1.0);
        await Verify(hidden, evaluator, skill.Id, TaskDifficulty.Hard, 1.0);
        await (await weak.Client.PostJson("candidates/me/skills", new AddCandidateSkillRequest(skill.Id, SkillLevel.Expert, 10))).Expect<CandidateSkillDto>(HttpStatusCode.Created);

        // Навык указан, но подтверждения нет: слабый кандидат находится только без фильтра «только подтверждённые».
        var any = await (await employer.Client.GetV($"candidates?skillIds={skill.Id}")).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(["Cand Strong", "Cand Weak"], any.Items.Select(i => i.FullName).Order().ToArray());
        Assert.DoesNotContain(any.Items, i => i.FullName.Contains("Hidden"));          // приватный профиль скрыт

        var verifiedOnly = await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&verifiedSkillsOnly=true")).Expect<PagedResult<CandidateSearchItemDto>>();
        var strongItem = Assert.Single(verifiedOnly.Items);
        Assert.Equal(strong.CandidateProfileId, strongItem.ProfileId);
        Assert.Equal(2, strongItem.VerifiedSkillsCount);
        Assert.Contains(strongItem.TopSkills, t => t.SkillId == skill.Id && t.Level == SkillLevel.Advanced);

        // Минимальный подтверждённый уровень.
        Assert.Single((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&minSkillLevel=Advanced")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);
        Assert.Empty((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&minSkillLevel=Expert")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);

        // Все навыки (AND) против любого (OR).
        var both = await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&skillIds={other.Id}&matchAllSkills=true")).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(strong.CandidateProfileId, Assert.Single(both.Items).ProfileId);
        var either = await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&skillIds={other.Id}&matchAllSkills=false")).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(2, either.TotalCount);

        // Профессия, образование, опыт, балл.
        var byProfession = await (await employer.Client.GetV($"candidates?professionId={profession.Id}")).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(strong.CandidateProfileId, Assert.Single(byProfession.Items).ProfileId);
        Assert.Single((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&minEducationLevel=Master")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);
        Assert.Single((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&minExperienceYears=5")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);
        Assert.Single((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&maxExperienceYears=3")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);
        Assert.Single((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&minVerifiedScore=90")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);
        Assert.Empty((await (await employer.Client.GetV($"candidates?skillIds={skill.Id}&minVerifiedScore=99")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);
        Assert.Single((await (await employer.Client.GetV("candidates?search=Strong")).Expect<PagedResult<CandidateSearchItemDto>>()).Items);

        // Невалидные параметры.
        await (await employer.Client.GetV("candidates?minVerifiedScore=150")).Problem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SearchSortsAndPaginates()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var employer = await _s.RegisterEmployerAsync();
        var skill = await _s.CreateSkillAsync();
        var a = await CandidateAsync("Aaa", 1, ProfileVisibility.Public);
        var b = await CandidateAsync("Bbb", 5, ProfileVisibility.Public);
        var c = await CandidateAsync("Ccc", 10, ProfileVisibility.Public);
        await Verify(a, evaluator, skill.Id, TaskDifficulty.Hard, 0.6);
        await Verify(b, evaluator, skill.Id, TaskDifficulty.Hard, 1.0);
        await Verify(c, evaluator, skill.Id, TaskDifficulty.Hard, 0.8);

        string Url(string extra) => $"candidates?skillIds={skill.Id}&{extra}";
        var byScore = await (await employer.Client.GetV(Url("sortBy=verifiedScore&descending=true"))).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(["Cand Bbb", "Cand Ccc", "Cand Aaa"], byScore.Items.Select(i => i.FullName).ToArray());

        var byExperience = await (await employer.Client.GetV(Url("sortBy=experience&descending=true"))).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(["Cand Ccc", "Cand Bbb", "Cand Aaa"], byExperience.Items.Select(i => i.FullName).ToArray());

        var byName = await (await employer.Client.GetV(Url("sortBy=name"))).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(["Cand Aaa", "Cand Bbb", "Cand Ccc"], byName.Items.Select(i => i.FullName).ToArray());

        var page2 = await (await employer.Client.GetV(Url("sortBy=name&pageSize=2&page=2"))).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.Equal(3, page2.TotalCount);
        Assert.Equal(2, page2.TotalPages);
        Assert.Equal("Cand Ccc", Assert.Single(page2.Items).FullName);
        Assert.False(page2.HasNext);
        Assert.True(page2.HasPrevious);
    }

    [Fact]
    public async Task EmployerSeesOnlyAllowedCandidateInformation()
    {
        var employer = await _s.RegisterEmployerAsync();
        var closed = await CandidateAsync("Closed", 3, ProfileVisibility.Public, showContacts: false);
        var open = await CandidateAsync("Open", 3, ProfileVisibility.EmployersOnly, showContacts: true);
        var hidden = await CandidateAsync("Private", 3, ProfileVisibility.Private, showContacts: true);

        var closedView = await (await employer.Client.GetV($"candidates/{closed.CandidateProfileId}")).Expect<CandidateDetailDto>();
        Assert.Null(closedView.Contacts);                       // контакты скрыты
        Assert.Equal("Cand Closed", closedView.FullName);

        var openView = await (await employer.Client.GetV($"candidates/{open.CandidateProfileId}")).Expect<CandidateDetailDto>();
        Assert.Equal(open.Email, openView.Contacts!.Email);
        Assert.Equal("+49 111 222", openView.Contacts.Phone);

        // Приватный профиль для работодателя «не существует».
        await (await employer.Client.GetV($"candidates/{hidden.CandidateProfileId}")).Expect(HttpStatusCode.NotFound);

        // В публичном списке нет ни e-mail, ни телефона.
        var raw = await (await employer.Client.GetV("candidates?search=Closed")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(closed.Email, raw);
        Assert.DoesNotContain("+49 111 222", raw);

        // Администратор видит всё, а кандидат — ничего.
        var admin = await _s.AdminAsync();
        await (await admin.Client.GetV($"candidates/{hidden.CandidateProfileId}")).Expect<CandidateDetailDto>();
        await (await closed.Client.GetV($"candidates/{open.CandidateProfileId}")).Expect(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FavoritesWorkOnlyForVisibleCandidates()
    {
        var employer = await _s.RegisterEmployerAsync();
        var other = await _s.RegisterEmployerAsync();
        var visible = await CandidateAsync("Fav", 3, ProfileVisibility.Public);
        var hidden = await CandidateAsync("Nope", 3, ProfileVisibility.Private);

        var fav = await (await employer.Client.PostJson($"favorites/{visible.CandidateProfileId}", new FavoriteNoteRequest("call next week")))
            .Expect<FavoriteDto>(HttpStatusCode.Created);
        Assert.Equal("call next week", fav.Note);
        Assert.True(fav.Candidate.IsFavorite);

        await (await employer.Client.PostJson($"favorites/{visible.CandidateProfileId}", new FavoriteNoteRequest(null))).Expect(HttpStatusCode.Conflict);
        await (await employer.Client.PostJson($"favorites/{hidden.CandidateProfileId}", new FavoriteNoteRequest(null))).Expect(HttpStatusCode.NotFound);

        var updated = await (await employer.Client.PutJson($"favorites/{visible.CandidateProfileId}", new FavoriteNoteRequest("hired?"))).Expect<FavoriteDto>();
        Assert.Equal("hired?", updated.Note);

        var search = await (await employer.Client.GetV("candidates?search=Fav")).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.True(search.Items.Single().IsFavorite);
        var otherSearch = await (await other.Client.GetV("candidates?search=Fav")).Expect<PagedResult<CandidateSearchItemDto>>();
        Assert.False(otherSearch.Items.Single().IsFavorite);          // избранное у каждого работодателя своё

        Assert.Single((await (await employer.Client.GetV("favorites")).Expect<PagedResult<FavoriteDto>>()).Items);
        Assert.Empty((await (await other.Client.GetV("favorites")).Expect<PagedResult<FavoriteDto>>()).Items);
        await (await other.Client.DeleteV($"favorites/{visible.CandidateProfileId}")).Expect(HttpStatusCode.NotFound);

        // Если кандидат закрыл профиль, он пропадает из избранного.
        await (await visible.Client.PutJson("candidates/me/visibility", new UpdateVisibilityRequest(ProfileVisibility.Private, false))).Expect<CandidateProfileDto>();
        Assert.Empty((await (await employer.Client.GetV("favorites")).Expect<PagedResult<FavoriteDto>>()).Items);

        await (await visible.Client.GetV("favorites")).Expect(HttpStatusCode.Forbidden);
        await (await employer.Client.DeleteV($"favorites/{visible.CandidateProfileId}")).Expect(HttpStatusCode.NoContent);
    }
}
