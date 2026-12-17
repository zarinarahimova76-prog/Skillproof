using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SkillProof.Application.Features.Assessments;
using SkillProof.Application.Features.Assignments;
using SkillProof.Application.Features.Auth;
using SkillProof.Application.Features.Catalog;
using SkillProof.Application.Features.Submissions;
using SkillProof.Application.Features.Tasks;
using SkillProof.Domain.Enums;

namespace SkillProof.IntegrationTests.Infrastructure;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

public static class HttpExtensions
{
    public const string V = "api/v1/";

    public static Task<HttpResponseMessage> PostJson<T>(this HttpClient c, string url, T body) => c.PostAsJsonAsync(V + url, body, Json.Options);
    public static Task<HttpResponseMessage> PutJson<T>(this HttpClient c, string url, T body) => c.PutAsJsonAsync(V + url, body, Json.Options);
    public static Task<HttpResponseMessage> PatchJson<T>(this HttpClient c, string url, T body) => c.PatchAsJsonAsync(V + url, body, Json.Options);
    public static Task<HttpResponseMessage> PostEmpty(this HttpClient c, string url) => c.PostAsync(V + url, null);
    public static Task<HttpResponseMessage> GetV(this HttpClient c, string url) => c.GetAsync(V + url);
    public static Task<HttpResponseMessage> DeleteV(this HttpClient c, string url) => c.DeleteAsync(V + url);

    /// <summary>Проверяет статус и десериализует тело; при несовпадении показывает тело ответа.</summary>
    public static async Task<T> Expect<T>(this HttpResponseMessage r, HttpStatusCode status = HttpStatusCode.OK)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == status, $"Expected {(int)status} but got {(int)r.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, Json.Options)!;
    }

    public static async Task Expect(this HttpResponseMessage r, HttpStatusCode status)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == status, $"Expected {(int)status} but got {(int)r.StatusCode}: {body}");
    }

    public static async Task<JsonElement> Problem(this HttpResponseMessage r, HttpStatusCode status)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == status, $"Expected {(int)status} but got {(int)r.StatusCode}: {body}");
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(body).RootElement;
    }

    public static void Bearer(this HttpClient c, string token) =>
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
}

public sealed class TestUser(HttpClient client, CurrentUserDto me, string email, string password, AuthResponse tokens)
{
    public HttpClient Client { get; } = client;
    public CurrentUserDto Me { get; } = me;
    public string Email { get; } = email;
    public string Password { get; } = password;
    public AuthResponse Tokens { get; } = tokens;
    public Guid UserId => Me.Id;
    public Guid CandidateProfileId => Me.CandidateProfileId!.Value;
}

/// <summary>Сценарные помощники: регистрация, вход, каталог, задания, проверка.</summary>
public sealed class Scenario(ApiFactory factory)
{
    public const string Password = "Str0ng-Passw0rd";
    private TestUser? _admin;

    public ApiFactory Factory => factory;
    public HttpClient Anonymous() => factory.CreateClient();
    public static string Unique(string prefix = "x") => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(28, prefix.Length + 9)];

    public async Task<TestUser> RegisterAsync(string kind, string? email = null)
    {
        email ??= $"{kind}-{Guid.NewGuid():N}@test.com";
        var anon = Anonymous();
        var reg = await anon.PostJson($"auth/register/{kind}", new RegisterRequest(email, Password, "Test", kind[..1].ToUpper() + kind[1..]));
        await reg.Expect<RegisterResponse>(HttpStatusCode.Created);

        var mail = factory.Emails.Last(email, "confirm");
        var userId = Guid.Parse(Regex.Match(mail.Body, "User id: ([0-9a-f-]{36})").Groups[1].Value);
        var token = Regex.Match(mail.Body, "Token: ([^<]+)</p>").Groups[1].Value;
        await (await anon.PostJson("auth/confirm-email", new ConfirmEmailRequest(userId, token))).Expect(HttpStatusCode.NoContent);

        return await LoginAsync(email, Password);
    }

    public Task<TestUser> RegisterCandidateAsync() => RegisterAsync("candidate");
    public Task<TestUser> RegisterEmployerAsync() => RegisterAsync("employer");

    public async Task<TestUser> LoginAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var tokens = await (await client.PostJson("auth/login", new LoginRequest(email, password))).Expect<AuthResponse>();
        client.Bearer(tokens.AccessToken);
        return new TestUser(client, tokens.User, email, password, tokens);
    }

    public async Task<TestUser> AdminAsync() => _admin ??= await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    public async Task<TestUser> CreateEvaluatorAsync()
    {
        var admin = await AdminAsync();
        var email = $"evaluator-{Guid.NewGuid():N}@test.com";
        await (await admin.Client.PostJson("admin/users", new SkillProof.Application.Features.Users.CreateStaffUserRequest(
            email, Password, "Eva", "Luator", "Evaluator"))).Expect(HttpStatusCode.Created);
        return await LoginAsync(email, Password);
    }

    public async Task<SkillDto> CreateSkillAsync(string? name = null, Guid? categoryId = null)
    {
        var admin = await AdminAsync();
        categoryId ??= (await (await admin.Client.PostJson("skill-categories",
            new SkillCategoryRequest(Unique("cat"), null))).Expect<SkillCategoryDto>(HttpStatusCode.Created)).Id;
        return await (await admin.Client.PostJson("skills", new SkillRequest(name ?? Unique("skill"), "desc", categoryId.Value)))
            .Expect<SkillDto>(HttpStatusCode.Created);
    }

    public async Task<ProfessionDto> CreateProfessionAsync()
    {
        var admin = await AdminAsync();
        return await (await admin.Client.PostJson("professions", new ProfessionRequest(Unique("prof"), null)))
            .Expect<ProfessionDto>(HttpStatusCode.Created);
    }

    /// <summary>Критерии: два критерия по 10 и 20 баллов (итого 30).</summary>
    public static IReadOnlyList<CriterionRequest> DefaultCriteria(Guid skillId) =>
        [new("Correctness", "Works as expected", 10, skillId), new("Code quality", "Readable code", 20, skillId)];

    public async Task<PracticalTaskDto> CreateTaskAsync(TestUser author, IReadOnlyList<Guid> skillIds,
        IReadOnlyList<CriterionRequest>? criteria = null, TaskDifficulty difficulty = TaskDifficulty.Medium,
        bool publish = true, Guid? professionId = null)
    {
        var request = new PracticalTaskRequest(Unique("Task"), "Implement the feature", "Use best practices", difficulty,
            professionId, 7, skillIds, criteria ?? DefaultCriteria(skillIds[0]));
        var task = await (await author.Client.PostJson("tasks", request)).Expect<PracticalTaskDto>(HttpStatusCode.Created);
        if (!publish) return task;
        return await (await author.Client.PostEmpty($"tasks/{task.Id}/publish")).Expect<PracticalTaskDto>();
    }

    public async Task<AssignmentDto> TakeAsync(TestUser candidate, Guid taskId) =>
        await (await candidate.Client.PostEmpty($"tasks/{taskId}/assignments")).Expect<AssignmentDto>(HttpStatusCode.Created);

    /// <summary>Кандидат создаёт черновик с текстом и отправляет его на проверку.</summary>
    public async Task<SubmissionDto> SubmitSolutionAsync(TestUser candidate, Guid assignmentId, string content = "My solution")
    {
        var draft = await (await candidate.Client.PostJson($"assignments/{assignmentId}/submissions", new SubmissionContentRequest(content)))
            .Expect<SubmissionDto>(HttpStatusCode.Created);
        return await (await candidate.Client.PostEmpty($"submissions/{draft.Id}/submit")).Expect<SubmissionDto>();
    }

    public async Task<AssessmentDto> StartReviewAsync(TestUser evaluator, Guid submissionId) =>
        await (await evaluator.Client.PostEmpty($"submissions/{submissionId}/review")).Expect<AssessmentDto>(HttpStatusCode.Created);

    public async Task<AssessmentDto> ScoreAndCompleteAsync(TestUser evaluator, AssessmentDto assessment, double fraction)
    {
        var scores = assessment.Scores.Select(s => new ScoreInput(s.CriterionId, Math.Round(s.MaxScore * fraction, 2), "ok")).ToList();
        await (await evaluator.Client.PutJson($"assessments/{assessment.Id}/scores", new SaveScoresRequest("overall", scores))).Expect<AssessmentDto>();
        return await (await evaluator.Client.PostJson($"assessments/{assessment.Id}/complete", new CompleteAssessmentRequest(null))).Expect<AssessmentDto>();
    }

    /// <summary>Полный цикл: кандидат берёт задание, отправляет решение, проверяющий оценивает на fraction от максимума.</summary>
    public async Task<AssessmentDto> CompleteTaskAsync(TestUser candidate, TestUser evaluator, PracticalTaskDto task, double fraction)
    {
        var assignment = await TakeAsync(candidate, task.Id);
        var submission = await SubmitSolutionAsync(candidate, assignment.Id);
        var assessment = await StartReviewAsync(evaluator, submission.Id);
        return await ScoreAndCompleteAsync(evaluator, assessment, fraction);
    }
}
