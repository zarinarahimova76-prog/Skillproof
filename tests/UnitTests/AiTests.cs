using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Features.Ai;
using SkillProof.Infrastructure.Services;

namespace SkillProof.UnitTests;

public class AiJsonTests
{
    [Fact]
    public void ParsesPlainJson() =>
        Assert.Equal("ok", AiJson.Parse("""{"a":"ok"}""").GetProperty("a").GetString());

    [Fact]
    public void ParsesJsonInsideMarkdownFenceAndProse() =>
        Assert.Equal(3, AiJson.Parse("Вот результат:\n```json\n{\"n\":3}\n```\nГотово").GetProperty("n").GetInt32());

    [Theory]
    [InlineData("")]
    [InlineData("нет json")]
    [InlineData("{ сломанный }")]
    [InlineData("} {")]
    public void InvalidResponseThrowsAiFailed(string text) => Assert.Throws<AiFailedException>(() => AiJson.Parse(text));

    [Fact]
    public void StrTrimsTruncatesAndIgnoresNonStrings()
    {
        var root = AiJson.Parse("""{"a":"  abcdef  ","b":5,"c":""}""");
        Assert.Equal("abc", AiJson.Str(root, "a", 3));
        Assert.Null(AiJson.Str(root, "b", 10));
        Assert.Null(AiJson.Str(root, "c", 10));
        Assert.Null(AiJson.Str(root, "missing", 10));
    }
}

public class AnthropicAiServiceTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct)));
            return respond(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string body) =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static AnthropicAiService Create(StubHandler handler, string? key = "test-key", int retries = 1) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") },
            Options.Create(new AnthropicOptions { ApiKey = key, Model = "test-model", MaxRetries = retries }),
            NullLogger<AnthropicAiService>.Instance);

    private static readonly AiPrompt Prompt = new("test", "system text", "user text", 100);

    [Fact]
    public async Task SendsExpectedRequestAndReturnsText()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK,
            """{"content":[{"type":"text","text":"{\"a\":1}"}],"usage":{"input_tokens":3,"output_tokens":4}}"""));
        var text = await Create(handler).CompleteAsync(Prompt, default);

        Assert.Equal("""{"a":1}""", text);
        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal("https://api.test/v1/messages", request.RequestUri!.ToString());
        Assert.Equal("test-key", request.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2023-06-01", request.Headers.GetValues("anthropic-version").Single());
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal("test-model", json.GetProperty("model").GetString());
        Assert.True(json.GetProperty("max_tokens").GetInt32() > 100); // запас на размышления модели
        Assert.Equal("medium", json.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Equal("system text", json.GetProperty("system").GetString());
        Assert.Equal("user", json.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("user text", json.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task WithoutKeyThrowsUnavailableAndDoesNotCallNetwork(string? key)
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, "{}"));
        var ai = Create(handler, key);
        Assert.False(ai.IsConfigured);
        await Assert.ThrowsAsync<AiUnavailableException>(() => ai.CompleteAsync(Prompt, default));
        Assert.Empty(handler.Calls);
    }

    [Fact]
    public async Task RetriesOnceOnRateLimitThenSucceeds()
    {
        var n = 0;
        var handler = new StubHandler(_ => ++n == 1
            ? Json((HttpStatusCode)429, "{}")
            : Json(HttpStatusCode.OK, """{"content":[{"type":"text","text":"ok"}]}"""));
        Assert.Equal("ok", await Create(handler).CompleteAsync(Prompt, default));
        Assert.Equal(2, handler.Calls.Count);
    }

    [Fact]
    public async Task PersistentServerErrorBecomesAiFailedWithoutLeakingProviderBody()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.InternalServerError, "secret provider details"));
        var ex = await Assert.ThrowsAsync<AiFailedException>(() => Create(handler, retries: 0).CompleteAsync(Prompt, default));
        Assert.DoesNotContain("secret", ex.Message);
        Assert.Single(handler.Calls);
    }

    [Fact]
    public async Task RejectedKeyBecomesUnavailable() =>
        await Assert.ThrowsAsync<AiUnavailableException>(() =>
            Create(new StubHandler(_ => Json(HttpStatusCode.Unauthorized, "{}"))).CompleteAsync(Prompt, default));

    [Theory]
    [InlineData("refusal")]
    [InlineData("max_tokens")]
    public async Task UnfinishedAnswerBecomesAiFailed(string reason) =>
        await Assert.ThrowsAsync<AiFailedException>(() =>
            Create(new StubHandler(_ => Json(HttpStatusCode.OK, "{\"stop_reason\":\"" + reason + "\",\"content\":[{\"type\":\"text\",\"text\":\"{}\"}]}")))
                .CompleteAsync(Prompt, default));

    [Fact]
    public async Task EmptyContentBecomesAiFailed() =>
        await Assert.ThrowsAsync<AiFailedException>(() =>
            Create(new StubHandler(_ => Json(HttpStatusCode.OK, """{"content":[]}"""))).CompleteAsync(Prompt, default));
}

public class GroqAiServiceTests
{
    private sealed class StubHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request, await request.Content!.ReadAsStringAsync(ct)));
            return responses[Math.Min(Calls.Count, responses.Length) - 1];
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string body) =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Answer(string finish = "stop") =>
        Json(HttpStatusCode.OK, "{\"choices\":[{\"message\":{\"content\":\"{}\"},\"finish_reason\":\"" + finish + "\"}]}");

    private static GroqAiService Create(StubHandler handler, string? key = "test-key") =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") },
            Options.Create(new GroqOptions { ApiKey = key, MaxInputChars = 50 }), NullLogger<GroqAiService>.Instance);

    private static readonly AiPrompt Prompt = new("test", "system text", "user text", 100);

    [Fact]
    public async Task SendsExpectedRequestAndReturnsText()
    {
        var handler = new StubHandler(Answer());
        Assert.Equal("{}", await Create(handler).CompleteAsync(Prompt, default));
        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal("https://api.test/openai/v1/chat/completions", request.RequestUri!.ToString());
        Assert.Equal("Bearer test-key", request.Headers.Authorization!.ToString());
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal("openai/gpt-oss-120b", json.GetProperty("model").GetString());
        Assert.Equal("json_object", json.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal("system text", json.GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.Equal("user text", json.GetProperty("messages")[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task TooLongInputIsExplainedWithoutCallingTheProvider()
    {
        var handler = new StubHandler(Answer());
        await Assert.ThrowsAsync<BusinessRuleException>(() => Create(handler).CompleteAsync(Prompt with { User = new string('a', 51) }, default));
        Assert.Empty(handler.Calls);
    }

    [Fact]
    public async Task RetriesWhenTheModelProducedInvalidJson()
    {
        var handler = new StubHandler(Json(HttpStatusCode.BadRequest, "{\"error\":{\"code\":\"json_validate_failed\"}}"), Answer());
        Assert.Equal("{}", await Create(handler).CompleteAsync(Prompt, default));
        Assert.Equal(2, handler.Calls.Count);
    }

    [Fact]
    public async Task DailyLimitDoesNotKeepTheUserWaiting()
    {
        var limited = Json((HttpStatusCode)429, "{}");
        limited.Headers.RetryAfter = new(TimeSpan.FromHours(1));
        var handler = new StubHandler(limited);
        await Assert.ThrowsAsync<AiFailedException>(() => Create(handler).CompleteAsync(Prompt, default));
        Assert.Single(handler.Calls);
    }

    [Fact]
    public async Task CutOffAnswerBecomesAiFailed() =>
        await Assert.ThrowsAsync<AiFailedException>(() => Create(new StubHandler(Answer("length"))).CompleteAsync(Prompt, default));

    [Fact]
    public async Task MissingOrRejectedKeyBecomesUnavailable()
    {
        Assert.False(Create(new StubHandler(Answer()), " ").IsConfigured);
        await Assert.ThrowsAsync<AiUnavailableException>(() => Create(new StubHandler(Answer()), " ").CompleteAsync(Prompt, default));
        await Assert.ThrowsAsync<AiUnavailableException>(() => Create(new StubHandler(Json(HttpStatusCode.Unauthorized, "{}"))).CompleteAsync(Prompt, default));
    }
}
