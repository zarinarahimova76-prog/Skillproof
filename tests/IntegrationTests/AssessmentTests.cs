using System.Net;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Assessments;
using SkillProof.Application.Features.Assignments;
using SkillProof.Application.Features.Notifications;
using SkillProof.Application.Features.Profiles;
using SkillProof.Application.Features.Submissions;
using SkillProof.Domain.Enums;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class AssessmentTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    [Fact]
    public async Task FullAssessmentVerifiesSkillAndUpdatesProfile()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: TaskDifficulty.Medium);

        var assignment = await _s.TakeAsync(candidate, task.Id);
        var submission = await _s.SubmitSolutionAsync(candidate, assignment.Id);

        // Очередь проверки содержит отправку.
        var queue = await (await evaluator.Client.GetV($"submissions/review-queue?taskId={task.Id}")).Expect<PagedResult<ReviewQueueItemDto>>();
        Assert.Equal(submission.Id, queue.Items.Single().SubmissionId);

        var assessment = await _s.StartReviewAsync(evaluator, submission.Id);
        Assert.Equal(AssessmentStatus.Draft, assessment.Status);
        Assert.Equal(2, assessment.Scores.Count);
        Assert.All(assessment.Scores, s => Assert.Null(s.Score));

        // Пока проверка не завершена, навык НЕ подтверждён и кандидат не видит черновик оценки.
        Assert.Empty(await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>());
        await (await candidate.Client.GetV($"assessments/{assessment.Id}")).Expect(HttpStatusCode.NotFound);
        var inReview = await (await candidate.Client.GetV($"assignments/{assignment.Id}")).Expect<AssignmentDto>();
        Assert.Equal(AssignmentStatus.UnderReview, inReview.Status);

        // 9/10 + 18/20 = 27/30 = 90 %
        var correctness = assessment.Scores.Single(s => s.Name == "Correctness");
        var quality = assessment.Scores.Single(s => s.Name == "Code quality");
        var saved = await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores", new SaveScoresRequest("Nice work",
            [new ScoreInput(correctness.CriterionId, 9, "almost perfect"), new ScoreInput(quality.CriterionId, 18, "clean")]))).Expect<AssessmentDto>();
        Assert.Equal(27, saved.TotalScore);
        Assert.Equal(30, saved.MaxScore);

        var done = await (await evaluator.Client.PostJson($"assessments/{assessment.Id}/complete", new CompleteAssessmentRequest("Final comment"))).Expect<AssessmentDto>();
        Assert.Equal(AssessmentStatus.Completed, done.Status);
        Assert.Equal(90, done.Percent);
        Assert.Equal(27, done.TotalScore);
        Assert.Equal("Final comment", done.Comment);
        Assert.Equal(90, done.SkillScores.Single(s => s.SkillId == skill.Id).Percent);

        // Навык подтверждён: балл 90 → «Advanced» по баллам, но задание Medium ограничивает уровень до Intermediate.
        var verified = await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>();
        var vs = Assert.Single(verified);
        Assert.True(vs.IsVerified);
        Assert.Equal(SkillLevel.Intermediate, vs.VerifiedLevel);
        Assert.Equal(90, vs.VerifiedScore);
        Assert.Equal(1, vs.VerifiedTasksCount);
        Assert.NotNull(vs.VerifiedAt);

        var profile = await (await candidate.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Equal(90, profile.VerifiedScore);
        Assert.Equal(1, profile.VerifiedSkillsCount);

        var finished = await (await candidate.Client.GetV($"assignments/{assignment.Id}")).Expect<AssignmentDto>();
        Assert.Equal(AssignmentStatus.Completed, finished.Status);
        Assert.Equal(90, finished.FinalPercent);

        // Кандидат видит свою оценку с разбивкой по критериям.
        var mine = await (await candidate.Client.GetV("assessments/mine")).Expect<PagedResult<AssessmentSummaryDto>>();
        Assert.Equal(90, mine.Items.Single().Percent);
        var detail = await (await candidate.Client.GetV($"assessments/{assessment.Id}")).Expect<AssessmentDto>();
        Assert.Equal(["Correctness", "Code quality"], detail.Scores.Select(s => s.Name).ToArray());
        Assert.Equal("almost perfect", detail.Scores[0].Comment);

        // Уведомления кандидату.
        var notes = await (await candidate.Client.GetV("notifications")).Expect<PagedResult<NotificationDto>>();
        Assert.Contains(notes.Items, n => n.Type == NotificationType.AssessmentCompleted);
        Assert.Contains(notes.Items, n => n.Type == NotificationType.SkillVerified);

        // Завершённую оценку изменить нельзя.
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores",
            new SaveScoresRequest(null, [new ScoreInput(correctness.CriterionId, 1, null)]))).Expect(HttpStatusCode.UnprocessableEntity);
        await (await evaluator.Client.PostJson($"assessments/{assessment.Id}/complete", new CompleteAssessmentRequest(null))).Expect(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task ScoringValidationAndOwnershipRules()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var colleague = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var other = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id]);
        var assignment = await _s.TakeAsync(candidate, task.Id);
        var submission = await _s.SubmitSolutionAsync(candidate, assignment.Id);

        // Кандидат и работодатель не могут проверять.
        await (await candidate.Client.PostEmpty($"submissions/{submission.Id}/review")).Expect(HttpStatusCode.Forbidden);

        var assessment = await _s.StartReviewAsync(evaluator, submission.Id);
        // Повторно взять ту же отправку на проверку нельзя.
        await (await colleague.Client.PostEmpty($"submissions/{submission.Id}/review")).Expect(HttpStatusCode.UnprocessableEntity);

        var first = assessment.Scores[0];
        // Балл выше максимума и отрицательный балл отклоняются.
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores",
            new SaveScoresRequest(null, [new ScoreInput(first.CriterionId, first.MaxScore + 1, null)]))).Problem(HttpStatusCode.BadRequest);
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores",
            new SaveScoresRequest(null, [new ScoreInput(first.CriterionId, -1, null)]))).Problem(HttpStatusCode.BadRequest);
        // Критерий из другого задания.
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores",
            new SaveScoresRequest(null, [new ScoreInput(Guid.NewGuid(), 1, null)]))).Problem(HttpStatusCode.BadRequest);

        // Завершить без оценок по всем критериям нельзя.
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores",
            new SaveScoresRequest(null, [new ScoreInput(first.CriterionId, 5, null)]))).Expect<AssessmentDto>();
        var incomplete = await evaluator.Client.PostJson($"assessments/{assessment.Id}/complete", new CompleteAssessmentRequest(null));
        var p = await incomplete.Problem(HttpStatusCode.UnprocessableEntity);
        Assert.Contains("Missing", p.GetProperty("detail").GetString());

        // Чужой проверяющий не может менять и завершать, а кандидаты — читать черновик.
        await (await colleague.Client.PutJson($"assessments/{assessment.Id}/scores",
            new SaveScoresRequest(null, [new ScoreInput(first.CriterionId, 1, null)]))).Expect(HttpStatusCode.Forbidden);
        await (await colleague.Client.PostJson($"assessments/{assessment.Id}/complete", new CompleteAssessmentRequest(null))).Expect(HttpStatusCode.Forbidden);
        await (await colleague.Client.GetV($"assessments/{assessment.Id}")).Expect(HttpStatusCode.Forbidden);
        await (await other.Client.GetV($"assessments/{assessment.Id}")).Expect(HttpStatusCode.Forbidden);

        // Админ может вмешаться.
        var admin = await _s.AdminAsync();
        await (await admin.Client.GetV($"assessments/{assessment.Id}")).Expect<AssessmentDto>();

        // Очередь «в работе» видна только владельцу проверки и администратору.
        var mine = await (await evaluator.Client.GetV("submissions/review-queue?status=UnderReview")).Expect<PagedResult<ReviewQueueItemDto>>();
        Assert.Contains(mine.Items, i => i.SubmissionId == submission.Id);
        var theirs = await (await colleague.Client.GetV("submissions/review-queue?status=UnderReview")).Expect<PagedResult<ReviewQueueItemDto>>();
        Assert.DoesNotContain(theirs.Items, i => i.SubmissionId == submission.Id);
    }

    [Fact]
    public async Task FailedAssessmentDoesNotVerifySkill()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: TaskDifficulty.Hard);

        var result = await _s.CompleteTaskAsync(candidate, evaluator, task, 0.4);
        Assert.Equal(40, result.Percent);

        Assert.Empty(await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>());
        // Навык фиксируется в профиле с результатом попытки, но без подтверждения.
        var all = await (await candidate.Client.GetV("candidates/me/skills")).Expect<List<CandidateSkillDto>>();
        var entry = Assert.Single(all);
        Assert.False(entry.IsVerified);
        Assert.Equal(40, entry.VerifiedScore);
        var profile = await (await candidate.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Equal(0, profile.VerifiedSkillsCount);
        Assert.Equal(0, profile.VerifiedScore);
    }

    [Theory]
    [InlineData(TaskDifficulty.Easy, 1.0, SkillLevel.Beginner)]
    [InlineData(TaskDifficulty.Medium, 1.0, SkillLevel.Intermediate)]
    [InlineData(TaskDifficulty.Expert, 1.0, SkillLevel.Expert)]
    [InlineData(TaskDifficulty.Expert, 0.75, SkillLevel.Intermediate)]
    [InlineData(TaskDifficulty.Hard, 0.55, SkillLevel.Beginner)]
    public async Task VerifiedLevelDependsOnScoreAndTaskDifficulty(TaskDifficulty difficulty, double fraction, SkillLevel expected)
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: difficulty);

        await _s.CompleteTaskAsync(candidate, evaluator, task, fraction);

        var verified = Assert.Single(await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>());
        Assert.Equal(expected, verified.VerifiedLevel);
    }

    [Fact]
    public async Task SkillScoreIsWeightedAverageAcrossTasks()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var easy = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: TaskDifficulty.Easy);
        var hard = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: TaskDifficulty.Hard);

        await _s.CompleteTaskAsync(candidate, evaluator, easy, 1.0);   // 100 %, вес 1
        var first = Assert.Single(await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>());
        Assert.Equal(100, first.VerifiedScore);
        Assert.Equal(SkillLevel.Beginner, first.VerifiedLevel);        // потолок — сложность Easy

        await _s.CompleteTaskAsync(candidate, evaluator, hard, 0.6);   // 60 %, вес 3 → (100·1 + 60·3) / 4 = 70
        var second = Assert.Single(await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>());
        Assert.Equal(70, second.VerifiedScore);
        Assert.Equal(2, second.VerifiedTasksCount);
        Assert.Equal(SkillLevel.Intermediate, second.VerifiedLevel);   // 70 по баллам, Hard-задание пройдено

        var profile = await (await candidate.Client.GetV("candidates/me")).Expect<CandidateProfileDto>();
        Assert.Equal(70, profile.VerifiedScore);
        var results = await (await candidate.Client.GetV("assessments/mine?sortBy=percent&descending=true")).Expect<PagedResult<AssessmentSummaryDto>>();
        Assert.Equal([100d, 60d], results.Items.Select(i => i.Percent).ToArray());
    }

    [Fact]
    public async Task SkillScoreUsesCriteriaLinkedToEachSkill()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var sql = await _s.CreateSkillAsync();
        var api = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [sql.Id, api.Id],
            [new("SQL queries", null, 10, sql.Id), new("REST design", null, 10, api.Id)], TaskDifficulty.Hard);

        var assignment = await _s.TakeAsync(candidate, task.Id);
        var submission = await _s.SubmitSolutionAsync(candidate, assignment.Id);
        var assessment = await _s.StartReviewAsync(evaluator, submission.Id);
        var scores = assessment.Scores.Select(s => new ScoreInput(s.CriterionId, s.Name == "SQL queries" ? 10 : 6, null)).ToList();
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores", new SaveScoresRequest(null, scores))).Expect<AssessmentDto>();
        var done = await (await evaluator.Client.PostJson($"assessments/{assessment.Id}/complete", new CompleteAssessmentRequest(null))).Expect<AssessmentDto>();

        Assert.Equal(80, done.Percent);
        Assert.Equal(100, done.SkillScores.Single(s => s.SkillId == sql.Id).Percent);
        Assert.Equal(60, done.SkillScores.Single(s => s.SkillId == api.Id).Percent);

        var verified = await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>();
        Assert.Equal(SkillLevel.Advanced, verified.Single(v => v.SkillId == sql.Id).VerifiedLevel);
        Assert.Equal(SkillLevel.Beginner, verified.Single(v => v.SkillId == api.Id).VerifiedLevel);
    }

    [Fact]
    public async Task RevisionRequestKeepsHistoryAndAllowsNewSubmissionVersion()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id], difficulty: TaskDifficulty.Medium);
        var assignment = await _s.TakeAsync(candidate, task.Id);
        var v1 = await _s.SubmitSolutionAsync(candidate, assignment.Id, "first attempt");
        var review = await _s.StartReviewAsync(evaluator, v1.Id);

        await (await evaluator.Client.PostJson($"assessments/{review.Id}/request-revision", new RequestRevisionRequest(""))).Problem(HttpStatusCode.BadRequest);
        var revision = await (await evaluator.Client.PostJson($"assessments/{review.Id}/request-revision", new RequestRevisionRequest("Please add tests"))).Expect<AssessmentDto>();
        Assert.Equal(AssessmentStatus.RevisionRequested, revision.Status);

        var state = await (await candidate.Client.GetV($"assignments/{assignment.Id}")).Expect<AssignmentDto>();
        Assert.Equal(AssignmentStatus.RevisionRequested, state.Status);
        Assert.True(state.DueAt >= state.AssignedAt.AddDays(3));

        // Кандидат видит замечание, старую версию править нельзя.
        var seen = await (await candidate.Client.GetV($"submissions/{v1.Id}")).Expect<SubmissionDto>();
        Assert.Equal(SubmissionStatus.RevisionRequested, seen.Status);
        Assert.Equal("Please add tests", seen.ReviewerComment);
        Assert.Null(seen.AssessmentPercent);
        await (await candidate.Client.PutJson($"submissions/{v1.Id}", new SubmissionContentRequest("hack"))).Expect(HttpStatusCode.UnprocessableEntity);
        var notes = await (await candidate.Client.GetV("notifications?unreadOnly=true")).Expect<PagedResult<NotificationDto>>();
        Assert.Contains(notes.Items, n => n.Type == NotificationType.RevisionRequested);

        // Вторая версия → новая проверка → завершение.
        var v2 = await _s.SubmitSolutionAsync(candidate, assignment.Id, "second attempt with tests");
        Assert.Equal(2, v2.Version);
        var review2 = await _s.StartReviewAsync(evaluator, v2.Id);
        var done = await _s.ScoreAndCompleteAsync(evaluator, review2, 1.0);
        Assert.Equal(100, done.Percent);

        var history = await (await candidate.Client.GetV($"assignments/{assignment.Id}/submissions")).Expect<List<SubmissionDto>>();
        Assert.Equal([1, 2], history.Select(h => h.Version).ToArray());
        Assert.Equal([SubmissionStatus.RevisionRequested, SubmissionStatus.Assessed], history.Select(h => h.Status).ToArray());

        // История оценивания сохранена: первая проверка осталась с запросом доработки.
        var oldReview = await (await candidate.Client.GetV($"assessments/{review.Id}")).Expect<AssessmentDto>();
        Assert.Equal(AssessmentStatus.RevisionRequested, oldReview.Status);
        Assert.Equal("Please add tests", oldReview.Comment);
        var summaries = await (await candidate.Client.GetV("assessments/mine")).Expect<PagedResult<AssessmentSummaryDto>>();
        Assert.Equal(2, summaries.TotalCount);
        Assert.Single(await (await candidate.Client.GetV("candidates/me/verified-skills")).Expect<List<CandidateSkillDto>>());
    }

    [Fact]
    public async Task EvaluatorSeesOwnEvaluatedAssessments()
    {
        var evaluator = await _s.CreateEvaluatorAsync();
        var colleague = await _s.CreateEvaluatorAsync();
        var candidate = await _s.RegisterCandidateAsync();
        var skill = await _s.CreateSkillAsync();
        var task = await _s.CreateTaskAsync(evaluator, [skill.Id]);
        await _s.CompleteTaskAsync(candidate, evaluator, task, 0.8);

        var mine = await (await evaluator.Client.GetV("assessments/evaluated?status=Completed")).Expect<PagedResult<AssessmentSummaryDto>>();
        Assert.Single(mine.Items);
        var theirs = await (await colleague.Client.GetV("assessments/evaluated")).Expect<PagedResult<AssessmentSummaryDto>>();
        Assert.Empty(theirs.Items);
        await (await candidate.Client.GetV("assessments/evaluated")).Expect(HttpStatusCode.Forbidden);
    }
}
