using System.Net;
using System.Net.Http.Headers;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Assignments;
using SkillProof.Application.Features.Submissions;
using SkillProof.Application.Features.Tasks;
using SkillProof.Domain.Enums;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class TaskAndSubmissionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    private static MultipartFormDataContent File(string name, byte[] content, string type = "application/octet-stream")
    {
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new MediaTypeHeaderValue(type);
        return new MultipartFormDataContent { { part, "file", name } };
    }

    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];

    [Fact]
    public async Task EvaluatorCreatesPublishesAndArchivesTasks()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();

        var draft = await _s.CreateTaskAsync(evaluator, [skill.Id], publish: false);
        Assert.Equal(PracticalTaskStatus.Draft, draft.Status);
        Assert.Equal(30, draft.TotalMaxScore);

        // Черновик скрыт от кандидатов.
        await (await candidate.Client.GetV($"tasks/{draft.Id}")).Expect(HttpStatusCode.NotFound);
        var list = await (await candidate.Client.GetV($"tasks?skillId={skill.Id}")).Expect<PagedResult<TaskListItemDto>>();
        Assert.DoesNotContain(list.Items, t => t.Id == draft.Id);
        await (await candidate.Client.PostEmpty($"tasks/{draft.Id}/assignments")).Expect(HttpStatusCode.UnprocessableEntity);

        var published = await (await evaluator.Client.PostEmpty($"tasks/{draft.Id}/publish")).Expect<PracticalTaskDto>();
        Assert.Equal(PracticalTaskStatus.Published, published.Status);
        Assert.NotNull(published.PublishedAt);

        list = await (await candidate.Client.GetV($"tasks?skillId={skill.Id}&sortBy=title")).Expect<PagedResult<TaskListItemDto>>();
        Assert.Contains(list.Items, t => t.Id == draft.Id);
        var detail = await (await candidate.Client.GetV($"tasks/{draft.Id}")).Expect<PracticalTaskDto>();
        Assert.Equal(2, detail.Criteria.Count);           // критерии открыты кандидату — прозрачность оценивания

        // Структуру опубликованного задания менять нельзя, текст — можно.
        var request = new PracticalTaskRequest("New", "Desc", null, TaskDifficulty.Hard, null, 5, [skill.Id], Scenario.DefaultCriteria(skill.Id));
        await (await evaluator.Client.PutJson($"tasks/{draft.Id}", request)).Expect(HttpStatusCode.UnprocessableEntity);
        var patched = await (await evaluator.Client.PatchJson($"tasks/{draft.Id}/content", new UpdateTaskContentRequest("Better title", "Better text", null))).Expect<PracticalTaskDto>();
        Assert.Equal("Better title", patched.Title);

        var archived = await (await evaluator.Client.PostEmpty($"tasks/{draft.Id}/archive")).Expect<PracticalTaskDto>();
        Assert.Equal(PracticalTaskStatus.Archived, archived.Status);
        await (await evaluator.Client.PostEmpty($"tasks/{draft.Id}/archive")).Expect(HttpStatusCode.UnprocessableEntity);
        list = await (await candidate.Client.GetV($"tasks?skillId={skill.Id}")).Expect<PagedResult<TaskListItemDto>>();
        Assert.DoesNotContain(list.Items, t => t.Id == draft.Id);
    }

    [Fact]
    public async Task DraftTaskCanBeFullyEdited()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var s1 = await _s.CreateSkillAsync();
        var s2 = await _s.CreateSkillAsync();
        var draft = await _s.CreateTaskAsync(evaluator, [s1.Id], publish: false);

        var request = new PracticalTaskRequest("Rewritten", "New description", null, TaskDifficulty.Hard, null, 3, [s2.Id, s1.Id],
            [new("Only criterion", null, 50, s2.Id)]);
        var updated = await (await evaluator.Client.PutJson($"tasks/{draft.Id}", request)).Expect<PracticalTaskDto>();

        Assert.Equal(TaskDifficulty.Hard, updated.Difficulty);
        Assert.Equal(2, updated.Skills.Count);
        Assert.Single(updated.Criteria);
        Assert.Equal(50, updated.TotalMaxScore);

        // Повторное обновление (набор навыков меняется разницей множеств) также работает.
        var again = request with { SkillIds = [s1.Id], Criteria = [new("Another", null, 10, s1.Id)] };
        updated = await (await evaluator.Client.PutJson($"tasks/{draft.Id}", again)).Expect<PracticalTaskDto>();
        Assert.Single(updated.Skills);
    }

    [Fact]
    public async Task TaskPublishingAndCriteriaRules()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var skill = await _s.CreateSkillAsync();
        var other = await _s.CreateSkillAsync();

        // Критерий ссылается на навык, которого нет среди навыков задания.
        var bad = new PracticalTaskRequest("T", "D", null, TaskDifficulty.Easy, null, 7, [skill.Id], [new("C", null, 10, other.Id)]);
        await (await evaluator.Client.PostJson("tasks", bad)).Problem(HttpStatusCode.BadRequest);

        // Несуществующий навык.
        await (await evaluator.Client.PostJson("tasks", bad with { SkillIds = [Guid.NewGuid()], Criteria = [] })).Problem(HttpStatusCode.BadRequest);

        // Без критериев и без навыков публикация невозможна.
        var noCriteria = await (await evaluator.Client.PostJson("tasks",
            new PracticalTaskRequest("T", "D", null, TaskDifficulty.Easy, null, 7, [skill.Id], []))).Expect<PracticalTaskDto>(HttpStatusCode.Created);
        await (await evaluator.Client.PostEmpty($"tasks/{noCriteria.Id}/publish")).Problem(HttpStatusCode.UnprocessableEntity);
        var noSkills = await (await evaluator.Client.PostJson("tasks",
            new PracticalTaskRequest("T", "D", null, TaskDifficulty.Easy, null, 7, [], [new("C", null, 5, null)]))).Expect<PracticalTaskDto>(HttpStatusCode.Created);
        await (await evaluator.Client.PostEmpty($"tasks/{noSkills.Id}/publish")).Problem(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task OnlyAuthorOrAdminCanModifyTask()
    {
        var author = await _s.CreateEvaluatorAsync();
        var colleague = await _s.CreateEvaluatorAsync();
        var admin = await _s.AdminAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(author, [skill.Id], publish: false);

        // Чужой черновик коллеге не виден.
        await (await colleague.Client.GetV($"tasks/{task.Id}")).Expect(HttpStatusCode.NotFound);
        await (await colleague.Client.PostEmpty($"tasks/{task.Id}/publish")).Expect(HttpStatusCode.Forbidden);
        await (await colleague.Client.PatchJson($"tasks/{task.Id}/content", new UpdateTaskContentRequest("Hacked", "Hacked", null))).Expect(HttpStatusCode.Forbidden);

        await (await admin.Client.PostEmpty($"tasks/{task.Id}/publish")).Expect<PracticalTaskDto>();
        // После публикации коллега видит задание, но по-прежнему не может его менять.
        await (await colleague.Client.GetV($"tasks/{task.Id}")).Expect<PracticalTaskDto>();
        await (await colleague.Client.PostEmpty($"tasks/{task.Id}/archive")).Expect(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SubmissionLifecycleWithLinksAndFiles()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id]);

        var assignment = await _s.TakeAsync(candidate, task.Id);
        Assert.Equal(AssignmentStatus.Assigned, assignment.Status);
        Assert.Equal(assignment.AssignedAt.AddDays(7), assignment.DueAt);
        await (await candidate.Client.PostEmpty($"tasks/{task.Id}/assignments")).Expect(HttpStatusCode.Conflict);

        var draft = await (await candidate.Client.PostJson($"assignments/{assignment.Id}/submissions", new SubmissionContentRequest(null)))
            .Expect<SubmissionDto>(HttpStatusCode.Created);
        Assert.Equal(1, draft.Version);
        Assert.Equal(SubmissionStatus.Draft, draft.Status);
        await (await candidate.Client.PostJson($"assignments/{assignment.Id}/submissions", new SubmissionContentRequest("dup"))).Expect(HttpStatusCode.Conflict);

        // Пустую отправку подтвердить нельзя.
        await (await candidate.Client.PostEmpty($"submissions/{draft.Id}/submit")).Expect(HttpStatusCode.UnprocessableEntity);

        // Ссылки: только http(s).
        await (await candidate.Client.PostJson($"submissions/{draft.Id}/links", new AddLinkRequest("javascript:alert(1)", null))).Problem(HttpStatusCode.BadRequest);
        var withLink = await (await candidate.Client.PostJson($"submissions/{draft.Id}/links", new AddLinkRequest("https://github.com/me/solution", "Repo")))
            .Expect<SubmissionDto>(HttpStatusCode.Created);
        Assert.Single(withLink.Attachments);

        // Файлы: белый список расширений и проверка сигнатуры.
        await (await candidate.Client.PostAsync(HttpExtensions.V + $"submissions/{draft.Id}/files", File("run.exe", [0x4D, 0x5A, 0x90])))
            .Problem(HttpStatusCode.BadRequest);
        await (await candidate.Client.PostAsync(HttpExtensions.V + $"submissions/{draft.Id}/files", File("fake.pdf", [0x4D, 0x5A, 0x90, 0x00])))
            .Problem(HttpStatusCode.BadRequest);
        var withFile = await (await candidate.Client.PostAsync(HttpExtensions.V + $"submissions/{draft.Id}/files", File("../../report.pdf", Pdf, "text/html")))
            .Expect<SubmissionDto>(HttpStatusCode.Created);
        var file = withFile.Attachments.Single(a => a.Type == AttachmentType.File);
        Assert.Equal("report.pdf", file.FileName);
        Assert.Equal("application/pdf", file.ContentType);

        // Автор скачивает файл, остальные — нет.
        var download = await candidate.Client.GetV($"submissions/{draft.Id}/attachments/{file.Id}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());

        var stranger = await _s.RegisterCandidateAsync();
        await (await stranger.Client.GetV($"submissions/{draft.Id}/attachments/{file.Id}/download")).Expect(HttpStatusCode.Forbidden);

        // Черновик не виден проверяющим.
        await (await evaluator.Client.GetV($"submissions/{draft.Id}")).Expect(HttpStatusCode.NotFound);

        // Удаление вложения и редактирование текста — пока черновик.
        await (await candidate.Client.DeleteV($"submissions/{draft.Id}/attachments/{withLink.Attachments[0].Id}")).Expect<SubmissionDto>();
        await (await candidate.Client.PutJson($"submissions/{draft.Id}", new SubmissionContentRequest("final text"))).Expect<SubmissionDto>();

        var sent = await (await candidate.Client.PostEmpty($"submissions/{draft.Id}/submit")).Expect<SubmissionDto>();
        Assert.Equal(SubmissionStatus.Submitted, sent.Status);
        Assert.NotNull(sent.SubmittedAt);

        // После отправки правки запрещены.
        await (await candidate.Client.PutJson($"submissions/{draft.Id}", new SubmissionContentRequest("sneaky"))).Expect(HttpStatusCode.UnprocessableEntity);
        await (await candidate.Client.PostJson($"submissions/{draft.Id}/links", new AddLinkRequest("https://x.dev", null))).Expect(HttpStatusCode.UnprocessableEntity);

        // Теперь проверяющий видит отправку и файл.
        var seen = await (await evaluator.Client.GetV($"submissions/{draft.Id}")).Expect<SubmissionDto>();
        Assert.Equal("final text", seen.Content);
        await (await evaluator.Client.GetV($"submissions/{draft.Id}/attachments/{file.Id}/download")).Expect(HttpStatusCode.OK);

        var history = await (await candidate.Client.GetV($"assignments/{assignment.Id}/submissions")).Expect<List<SubmissionDto>>();
        Assert.Single(history);
    }

    [Fact]
    public async Task OtherCandidatesCannotAccessSubmissionsOrAssignments()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var owner = await _s.RegisterCandidateAsync();
        var intruder = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id]);
        var assignment = await _s.TakeAsync(owner, task.Id);
        var draft = await (await owner.Client.PostJson($"assignments/{assignment.Id}/submissions", new SubmissionContentRequest("secret")))
            .Expect<SubmissionDto>(HttpStatusCode.Created);

        await (await intruder.Client.GetV($"assignments/{assignment.Id}")).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.GetV($"assignments/{assignment.Id}/submissions")).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.GetV($"submissions/{draft.Id}")).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.PutJson($"submissions/{draft.Id}", new SubmissionContentRequest("overwritten"))).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.PostJson($"submissions/{draft.Id}/links", new AddLinkRequest("https://evil.example", null))).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.PostEmpty($"submissions/{draft.Id}/submit")).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.PostEmpty($"assignments/{assignment.Id}/cancel")).Expect(HttpStatusCode.Forbidden);
        await (await intruder.Client.PostJson($"assignments/{assignment.Id}/submissions", new SubmissionContentRequest("x"))).Expect(HttpStatusCode.Forbidden);

        var mine = await (await intruder.Client.GetV("assignments/mine")).Expect<PagedResult<AssignmentDto>>();
        Assert.Empty(mine.Items);
        // Проверяющий видит назначение.
        await (await evaluator.Client.GetV($"assignments/{assignment.Id}")).Expect<AssignmentDto>();
    }

    [Fact]
    public async Task CandidateCannotHaveMoreThanFiveActiveAssignments()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();

        var assignments = new List<AssignmentDto>();
        for (var i = 0; i < 5; i++)
            assignments.Add(await _s.TakeAsync(candidate, (await _s.CreateTaskAsync(evaluator, [skill.Id])).Id));

        var sixth = await _s.CreateTaskAsync(evaluator, [skill.Id]);
        await (await candidate.Client.PostEmpty($"tasks/{sixth.Id}/assignments")).Expect(HttpStatusCode.UnprocessableEntity);

        // После отказа от одного задания слот освобождается.
        var cancelled = await (await candidate.Client.PostEmpty($"assignments/{assignments[0].Id}/cancel")).Expect<AssignmentDto>();
        Assert.Equal(AssignmentStatus.Cancelled, cancelled.Status);
        await _s.TakeAsync(candidate, sixth.Id);

        var page = await (await candidate.Client.GetV("assignments/mine?status=Cancelled")).Expect<PagedResult<AssignmentDto>>();
        Assert.Single(page.Items);
    }
}

/// <summary>Сроки выполнения проверяются на управляемых часах.</summary>
public class AssignmentDeadlineTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task OverdueAssignmentExpiresAndCanBeRestarted()
    {
        var s = new Scenario(factory);
        var evaluator = await s.CreateEvaluatorAsync();
        var candidate = await s.RegisterCandidateAsync();
        var skill = await s.CreateSkillAsync();
        var task = await s.CreateTaskAsync(evaluator, [skill.Id]);
        var assignment = await s.TakeAsync(candidate, task.Id);
        var draft = await (await candidate.Client.PostJson($"assignments/{assignment.Id}/submissions", new SubmissionContentRequest("late work")))
            .Expect<SubmissionDto>(HttpStatusCode.Created);

        factory.Clock.Advance(TimeSpan.FromDays(8)); // срок — 7 дней

        // Отправка после дедлайна отклоняется, назначение переходит в Expired.
        await (await candidate.Client.PostEmpty($"submissions/{draft.Id}/submit")).Problem(HttpStatusCode.UnprocessableEntity);
        var expired = await (await candidate.Client.GetV($"assignments/{assignment.Id}")).Expect<AssignmentDto>();
        Assert.Equal(AssignmentStatus.Expired, expired.Status);
        await (await candidate.Client.PostJson($"assignments/{assignment.Id}/submissions", new SubmissionContentRequest("x"))).Expect(HttpStatusCode.UnprocessableEntity);

        // Перезапуск даёт новый срок.
        var restarted = await (await candidate.Client.PostEmpty($"assignments/{assignment.Id}/restart")).Expect<AssignmentDto>();
        Assert.Equal(AssignmentStatus.Assigned, restarted.Status);
        Assert.True(restarted.DueAt > expired.DueAt);
        await (await candidate.Client.PostEmpty($"submissions/{draft.Id}/submit")).Expect<SubmissionDto>();
    }
}
