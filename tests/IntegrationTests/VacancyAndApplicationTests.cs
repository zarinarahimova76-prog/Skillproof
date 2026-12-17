using System.Net;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Applications;
using SkillProof.Application.Features.Companies;
using SkillProof.Application.Features.Notifications;
using SkillProof.Application.Features.Profiles;
using SkillProof.Application.Features.Search;
using SkillProof.Application.Features.Vacancies;
using SkillProof.Domain.Enums;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class VacancyAndApplicationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    private async Task<(TestUser Employer, CompanyDto Company)> EmployerWithCompanyAsync()
    {
        var employer = await _s.RegisterEmployerAsync();
        var company = await (await employer.Client.PostJson("companies",
            new CompanyRequest(Scenario.Unique("Company"), "About", null, "IT", "Berlin", 10))).Expect<CompanyDto>(HttpStatusCode.Created);
        return (employer, company);
    }

    private static CreateVacancyRequest NewVacancy(Guid companyId, IEnumerable<Guid> skills, string? title = null, int? min = 3000, int? max = 5000,
        SeniorityLevel seniority = SeniorityLevel.Middle, WorkFormat format = WorkFormat.Remote) => new()
    {
        CompanyId = companyId,
        Title = title ?? Scenario.Unique("Vacancy"),
        Description = "Great job",
        Requirements = "Experience",
        Seniority = seniority,
        WorkFormat = format,
        EmploymentType = EmploymentType.FullTime,
        Location = "Berlin",
        SalaryMin = min,
        SalaryMax = max,
        SalaryCurrency = min is null && max is null ? null : "EUR",
        Skills = skills.Select(id => new VacancySkillRequest(id, true, SkillLevel.Intermediate)).ToList()
    };

    private async Task<VacancyDto> PublishedVacancyAsync(TestUser employer, CompanyDto company, params Guid[] skills)
    {
        var v = await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, skills))).Expect<VacancyDto>(HttpStatusCode.Created);
        return await (await employer.Client.PostEmpty($"vacancies/{v.Id}/publish")).Expect<VacancyDto>();
    }

    [Fact]
    public async Task VacancyLifecycleDraftPublishCloseArchive()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();

        var draft = await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, [skill.Id]))).Expect<VacancyDto>(HttpStatusCode.Created);
        Assert.Equal(VacancyStatus.Draft, draft.Status);
        Assert.Equal(company.Name, draft.CompanyName);
        Assert.Equal(0, draft.ApplicationsCount);

        // Черновик не виден кандидатам ни в поиске, ни напрямую.
        await (await candidate.Client.GetV($"vacancies/{draft.Id}")).Expect(HttpStatusCode.NotFound);
        var search = await (await candidate.Client.GetV($"vacancies?companyId={company.Id}")).Expect<PagedResult<VacancyListItemDto>>();
        Assert.Empty(search.Items);

        // Обновление: меняем навыки, зарплату и название.
        var skill2 = await _s.CreateSkillAsync();
        var updated = await (await employer.Client.PutJson($"vacancies/{draft.Id}", NewVacancy(company.Id, [skill2.Id], "Renamed", 4000, 6000))).Expect<VacancyDto>();
        Assert.Equal("Renamed", updated.Title);
        Assert.Equal(skill2.Id, Assert.Single(updated.Skills).SkillId);
        Assert.Equal(6000, updated.SalaryMax);

        var published = await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/publish")).Expect<VacancyDto>();
        Assert.Equal(VacancyStatus.Published, published.Status);
        Assert.NotNull(published.PublishedAt);
        await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/publish")).Expect(HttpStatusCode.UnprocessableEntity);

        var asCandidate = await (await candidate.Client.GetV($"vacancies/{draft.Id}")).Expect<VacancyDto>();
        Assert.Null(asCandidate.ApplicationsCount);                    // счётчик откликов — только сотрудникам компании

        var closed = await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/close")).Expect<VacancyDto>();
        Assert.Equal(VacancyStatus.Closed, closed.Status);
        await (await employer.Client.PutJson($"vacancies/{draft.Id}", NewVacancy(company.Id, [skill2.Id]))).Expect(HttpStatusCode.UnprocessableEntity);
        await (await candidate.Client.GetV($"vacancies/{draft.Id}")).Expect(HttpStatusCode.NotFound);   // закрытая вакансия скрыта

        await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/publish")).Expect<VacancyDto>();    // повторное открытие
        var archived = await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/archive")).Expect<VacancyDto>();
        Assert.Equal(VacancyStatus.Archived, archived.Status);
        await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/archive")).Expect(HttpStatusCode.UnprocessableEntity);
        await (await employer.Client.PostEmpty($"vacancies/{draft.Id}/publish")).Expect(HttpStatusCode.UnprocessableEntity);

        var mine = await (await employer.Client.GetV("vacancies/mine?status=Archived")).Expect<PagedResult<VacancyListItemDto>>();
        Assert.Contains(mine.Items, v => v.Id == draft.Id);
    }

    [Fact]
    public async Task VacancyValidationRules()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var skill = await _s.CreateSkillAsync();

        await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, [skill.Id], min: 9000, max: 1000))).Problem(HttpStatusCode.BadRequest);
        await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, [Guid.NewGuid()]))).Problem(HttpStatusCode.BadRequest);
        await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, [skill.Id]))).Expect<VacancyDto>(HttpStatusCode.Created);

        // Без навыков опубликовать нельзя.
        var noSkills = await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, Array.Empty<Guid>()))).Expect<VacancyDto>(HttpStatusCode.Created);
        await (await employer.Client.PostEmpty($"vacancies/{noSkills.Id}/publish")).Problem(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task OnlyCompanyMembersManageVacancies()
    {
        var (owner, company) = await EmployerWithCompanyAsync();
        var (outsider, _) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();

        // Нельзя создавать вакансии от имени чужой компании.
        await (await outsider.Client.PostJson("vacancies", NewVacancy(company.Id, [skill.Id]))).Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PostJson("vacancies", NewVacancy(company.Id, [skill.Id]))).Expect(HttpStatusCode.Forbidden);

        var vacancy = await PublishedVacancyAsync(owner, company, skill.Id);
        await (await outsider.Client.PutJson($"vacancies/{vacancy.Id}", NewVacancy(company.Id, [skill.Id]))).Expect(HttpStatusCode.Forbidden);
        await (await outsider.Client.PostEmpty($"vacancies/{vacancy.Id}/close")).Expect(HttpStatusCode.Forbidden);
        await (await outsider.Client.PostEmpty($"vacancies/{vacancy.Id}/archive")).Expect(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetV($"vacancies/{vacancy.Id}/applications")).Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PostEmpty($"vacancies/{vacancy.Id}/close")).Expect(HttpStatusCode.Forbidden);

        // В «моих вакансиях» чужие не показываются.
        var mine = await (await outsider.Client.GetV("vacancies/mine")).Expect<PagedResult<VacancyListItemDto>>();
        Assert.DoesNotContain(mine.Items, v => v.Id == vacancy.Id);

        // Рекрутёр компании получает доступ.
        await (await owner.Client.PostJson($"companies/{company.Id}/members", new AddCompanyMemberRequest(outsider.Email, CompanyMemberRole.Recruiter)))
            .Expect<CompanyMemberDto>(HttpStatusCode.Created);
        await (await outsider.Client.PostEmpty($"vacancies/{vacancy.Id}/close")).Expect<VacancyDto>();
    }

    [Fact]
    public async Task CandidatesSearchFilterAndSortVacancies()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var profession = await _s.CreateProfessionAsync();
        var tag = Scenario.Unique("Zeta");

        async Task<VacancyDto> Make(string title, int min, int max, SeniorityLevel seniority, WorkFormat format, Guid[] skills)
        {
            var req = NewVacancy(company.Id, skills, $"{tag} {title}", min, max, seniority, format);
            var v = await (await employer.Client.PostJson("vacancies", req)).Expect<VacancyDto>(HttpStatusCode.Created);
            return await (await employer.Client.PostEmpty($"vacancies/{v.Id}/publish")).Expect<VacancyDto>();
        }

        var junior = await Make("Junior dev", 1000, 2000, SeniorityLevel.Junior, WorkFormat.Office, [skill.Id]);
        var senior = await Make("Senior dev", 6000, 9000, SeniorityLevel.Senior, WorkFormat.Remote, [skill.Id]);
        await Make("Cook", 2000, 3000, SeniorityLevel.Middle, WorkFormat.Hybrid, [(await _s.CreateSkillAsync()).Id]);

        async Task<List<VacancyListItemDto>> Query(string q) =>
            (await (await candidate.Client.GetV($"vacancies?search={tag}&{q}")).Expect<PagedResult<VacancyListItemDto>>()).Items.ToList();

        Assert.Equal(3, (await Query("")).Count);
        Assert.Equal([senior.Id], (await Query("seniority=Senior")).Select(v => v.Id));
        Assert.Equal([junior.Id], (await Query("workFormat=Office")).Select(v => v.Id));
        Assert.Equal(2, (await Query($"skillIds={skill.Id}")).Count);
        Assert.Equal([senior.Id], (await Query("salaryFrom=5000")).Select(v => v.Id));
        Assert.Equal(new[] { "Senior dev", "Junior dev" }.Select(t => $"{tag} {t}"),
            (await Query($"skillIds={skill.Id}&sortBy=salary&descending=true")).Select(v => v.Title));
        Assert.Equal(2, (await Query("pageSize=2")).Count);
        Assert.Single((await Query("pageSize=5")).Where(v => v.Title.EndsWith("Cook")));
        Assert.Equal(3, (await (await candidate.Client.GetV($"vacancies?search={tag}&pageSize=2")).Expect<PagedResult<VacancyListItemDto>>()).TotalCount);
        Assert.Empty(await Query($"professionId={profession.Id}"));
        Assert.Empty(await Query("location=Atlantis"));
    }

    [Fact]
    public async Task CandidateAppliesAtMostOncePerVacancy()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var second = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var vacancy = await PublishedVacancyAsync(employer, company, skill.Id);

        var app = await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest("Hire me!")))
            .Expect<ApplicationDto>(HttpStatusCode.Created);
        Assert.Equal(ApplicationStatus.Pending, app.Status);
        Assert.Equal("Hire me!", app.CoverLetter);

        // Повторный отклик запрещён — в том числе после отзыва.
        var dup = await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest("again"));
        var p = await dup.Problem(HttpStatusCode.Conflict);
        Assert.Equal("conflict", p.GetProperty("code").GetString());

        await (await candidate.Client.PostEmpty($"applications/{app.Id}/withdraw")).Expect<ApplicationDto>();
        await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest("third time"))).Expect(HttpStatusCode.Conflict);

        // Другой кандидат откликнуться может.
        await (await second.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest(null))).Expect<ApplicationDto>(HttpStatusCode.Created);

        // Работодатель и неизвестная вакансия.
        await (await employer.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest(null))).Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PostJson($"vacancies/{Guid.NewGuid()}/applications", new ApplyRequest(null))).Expect(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ConcurrentDuplicateApplicationsCreateOnlyOne()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var vacancy = await PublishedVacancyAsync(employer, company, (await _s.CreateSkillAsync()).Id);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest("race"))));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.True(r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.InternalServerError, r.StatusCode.ToString()));

        var mine = await (await candidate.Client.GetV("applications/mine")).Expect<PagedResult<ApplicationDto>>();
        Assert.Single(mine.Items);
    }

    [Fact]
    public async Task CannotApplyToUnpublishedOrClosedVacancies()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var draft = await (await employer.Client.PostJson("vacancies", NewVacancy(company.Id, [skill.Id]))).Expect<VacancyDto>(HttpStatusCode.Created);
        await (await candidate.Client.PostJson($"vacancies/{draft.Id}/applications", new ApplyRequest(null))).Expect(HttpStatusCode.UnprocessableEntity);

        var open = await PublishedVacancyAsync(employer, company, skill.Id);
        await (await employer.Client.PostEmpty($"vacancies/{open.Id}/close")).Expect<VacancyDto>();
        await (await candidate.Client.PostJson($"vacancies/{open.Id}/applications", new ApplyRequest(null))).Expect(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task EmployerReviewsApplicationsThroughStatusWorkflow()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var (outsider, _) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var other = await _s.RegisterCandidateAsync();
        var vacancy = await PublishedVacancyAsync(employer, company, (await _s.CreateSkillAsync()).Id);
        var app = await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest("hi"))).Expect<ApplicationDto>(HttpStatusCode.Created);

        // Список откликов: только для своей компании.
        var list = await (await employer.Client.GetV($"vacancies/{vacancy.Id}/applications?status=Pending")).Expect<PagedResult<ApplicationDto>>();
        Assert.Equal(app.Id, Assert.Single(list.Items).Id);
        await (await outsider.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Reviewing, null))).Expect(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetV($"applications/{app.Id}")).Expect(HttpStatusCode.Forbidden);
        await (await other.Client.GetV($"applications/{app.Id}")).Expect(HttpStatusCode.Forbidden);
        await (await candidate.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Accepted, null))).Expect(HttpStatusCode.Forbidden);
        await (await other.Client.PostEmpty($"applications/{app.Id}/withdraw")).Expect(HttpStatusCode.Forbidden);

        // Недопустимые и запрещённые переходы.
        await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Interview, null))).Problem(HttpStatusCode.UnprocessableEntity);
        await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Withdrawn, null))).Problem(HttpStatusCode.BadRequest);
        await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Pending, null))).Problem(HttpStatusCode.BadRequest);

        foreach (var status in new[] { ApplicationStatus.Reviewing, ApplicationStatus.Shortlisted, ApplicationStatus.Interview })
        {
            var moved = await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(status, $"note {status}"))).Expect<ApplicationDto>();
            Assert.Equal(status, moved.Status);
        }
        var accepted = await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Accepted, "welcome"))).Expect<ApplicationDto>();
        Assert.Equal("welcome", accepted.EmployerNote);

        // Решение принято: ни работодатель, ни кандидат статус уже не меняют.
        await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Rejected, null))).Expect(HttpStatusCode.UnprocessableEntity);
        await (await candidate.Client.PostEmpty($"applications/{app.Id}/withdraw")).Expect(HttpStatusCode.UnprocessableEntity);

        // Кандидат видит статус, но не внутренние заметки.
        var detail = await (await candidate.Client.GetV($"applications/{app.Id}")).Expect<ApplicationDetailDto>();
        Assert.Equal(ApplicationStatus.Accepted, detail.Application.Status);
        Assert.Null(detail.Application.EmployerNote);
        var history = await (await candidate.Client.GetV("applications/mine?status=Accepted")).Expect<PagedResult<ApplicationDto>>();
        Assert.Single(history.Items);

        // Уведомления: работодатель получил отклик, кандидат — смену статусов.
        var employerNotes = await (await employer.Client.GetV("notifications")).Expect<PagedResult<NotificationDto>>();
        Assert.Contains(employerNotes.Items, n => n.Type == NotificationType.ApplicationReceived && n.RelatedEntityId == app.Id);
        var candidateNotes = await (await candidate.Client.GetV("notifications")).Expect<PagedResult<NotificationDto>>();
        Assert.Equal(4, candidateNotes.Items.Count(n => n.Type == NotificationType.ApplicationStatusChanged));
    }

    [Fact]
    public async Task WithdrawalIsAllowedBeforeDecisionAndNotifiesEmployer()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var vacancy = await PublishedVacancyAsync(employer, company, (await _s.CreateSkillAsync()).Id);
        var app = await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest(null))).Expect<ApplicationDto>(HttpStatusCode.Created);
        await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Reviewing, null))).Expect<ApplicationDto>();

        var withdrawn = await (await candidate.Client.PostEmpty($"applications/{app.Id}/withdraw")).Expect<ApplicationDto>();
        Assert.Equal(ApplicationStatus.Withdrawn, withdrawn.Status);
        await (await candidate.Client.PostEmpty($"applications/{app.Id}/withdraw")).Expect(HttpStatusCode.UnprocessableEntity);
        await (await employer.Client.PutJson($"applications/{app.Id}/status", new UpdateApplicationStatusRequest(ApplicationStatus.Rejected, null))).Expect(HttpStatusCode.UnprocessableEntity);

        var notes = await (await employer.Client.GetV("notifications?unreadOnly=true")).Expect<PagedResult<NotificationDto>>();
        Assert.Contains(notes.Items, n => n.Type == NotificationType.ApplicationWithdrawn);
    }

    [Fact]
    public async Task ApplicantProfileIsVisibleToEmployerEvenIfPrivate()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();   // профиль приватный по умолчанию
        var vacancy = await PublishedVacancyAsync(employer, company, (await _s.CreateSkillAsync()).Id);

        await (await employer.Client.GetV($"candidates/{candidate.CandidateProfileId}")).Expect(HttpStatusCode.NotFound);

        var app = await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest("letter"))).Expect<ApplicationDto>(HttpStatusCode.Created);
        var detail = await (await employer.Client.GetV($"applications/{app.Id}")).Expect<ApplicationDetailDto>();
        Assert.Equal(candidate.CandidateProfileId, detail.Candidate.ProfileId);
        Assert.Equal(candidate.Email, detail.Candidate.Contacts!.Email);   // кандидат сам откликнулся — контакты доступны

        // Но это не открывает профиль в общем поиске.
        await (await employer.Client.GetV($"candidates/{candidate.CandidateProfileId}")).Expect(HttpStatusCode.NotFound);
        var applicants = await (await employer.Client.GetV($"vacancies/{vacancy.Id}/applications?sortBy=verifiedScore&descending=true")).Expect<PagedResult<ApplicationDto>>();
        Assert.Single(applicants.Items);
    }

    [Fact]
    public async Task NotificationsCanBeReadAndAreIsolatedPerUser()
    {
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var vacancy = await PublishedVacancyAsync(employer, company, (await _s.CreateSkillAsync()).Id);
        await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest(null))).Expect<ApplicationDto>(HttpStatusCode.Created);

        var count = await (await employer.Client.GetV("notifications/unread-count")).Content.ReadAsStringAsync();
        Assert.Contains("\"count\":1", count);

        var note = (await (await employer.Client.GetV("notifications")).Expect<PagedResult<NotificationDto>>()).Items.Single();
        await (await candidate.Client.PostEmpty($"notifications/{note.Id}/read")).Expect(HttpStatusCode.NotFound);   // чужое уведомление
        await (await employer.Client.PostEmpty($"notifications/{note.Id}/read")).Expect(HttpStatusCode.NoContent);
        Assert.Empty((await (await employer.Client.GetV("notifications?unreadOnly=true")).Expect<PagedResult<NotificationDto>>()).Items);

        await (await employer.Client.PostEmpty("notifications/read-all")).Expect(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task VerifiedSkillsAreVisibleToEmployersInApplications()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var (employer, company) = await EmployerWithCompanyAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: TaskDifficulty.Hard);
        await _s.CompleteTaskAsync(candidate, evaluator, task, 0.9);
        var vacancy = await PublishedVacancyAsync(employer, company, skill.Id);

        var app = await (await candidate.Client.PostJson($"vacancies/{vacancy.Id}/applications", new ApplyRequest(null))).Expect<ApplicationDto>(HttpStatusCode.Created);
        Assert.Equal(90, app.CandidateVerifiedScore);
        var detail = await (await employer.Client.GetV($"applications/{app.Id}")).Expect<ApplicationDetailDto>();
        var verified = Assert.Single(detail.Candidate.Skills, s => s.IsVerified);
        Assert.Equal(SkillLevel.Advanced, verified.VerifiedLevel);
        Assert.Equal(90, Assert.Single(detail.Candidate.CompletedTasks).Percent);
    }
}
