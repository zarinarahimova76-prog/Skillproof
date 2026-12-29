using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;

namespace SkillProof.Infrastructure.Services;

/// <summary>Клиент Groq (Chat Completions): открытые модели, есть бесплатный тариф. В логи не попадает содержимое запросов и ответов.</summary>
internal sealed class GroqAiService(HttpClient http, IOptions<GroqOptions> options, ILogger<GroqAiService> logger) : IAiService
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(20);
    private readonly GroqOptions _o = options.Value;

    public bool IsConfigured => _o.IsConfigured;

    public async Task<string> CompleteAsync(AiPrompt prompt, CancellationToken ct)
    {
        if (!IsConfigured) throw new AiUnavailableException();
        // На бесплатном тарифе вход и ответ вместе ограничены 8000 токенов в минуту: длинный запрос сервис отклонит.
        if (prompt.User.Length > _o.MaxInputChars)
            throw new BusinessRuleException($"Слишком много текста для проверки ИИ: {prompt.User.Length} знаков при лимите {_o.MaxInputChars} вместе с условием. Сократите текст или приложенные файлы.");

        var body = new ChatRequest(_o.Model, [new("system", prompt.System), new("user", prompt.User)], _o.MaxOutputTokens,
            new("json_object"), string.IsNullOrWhiteSpace(_o.Effort) ? null : _o.Effort);
        var started = DateTime.UtcNow;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "openai/v1/chat/completions") { Content = JsonContent.Create(body) };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _o.ApiKey!.Trim());
                request.Headers.UserAgent.ParseAdd("dotnet-client/1.0");
                using var response = await http.SendAsync(request, ct);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<ChatResponse>(ct);
                    var choice = result?.Choices?.FirstOrDefault();
                    logger.LogInformation("AI {Feature} ok in {Ms} ms, tokens in/out: {In}/{Out}, finish: {Finish}", prompt.Feature,
                        (int)(DateTime.UtcNow - started).TotalMilliseconds, result?.Usage?.PromptTokens, result?.Usage?.CompletionTokens, choice?.FinishReason);
                    if (choice?.FinishReason == "length") throw new AiFailedException("The AI answer was cut off.");
                    if (string.IsNullOrWhiteSpace(choice?.Message?.Content)) throw new AiFailedException("The AI provider returned an empty response.");
                    return choice.Message.Content;
                }

                var status = (int)response.StatusCode;
                logger.LogWarning("AI {Feature} provider status {Status} (attempt {Attempt})", prompt.Feature, status, attempt + 1);
                var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1 + attempt);
                // 400 json_validate_failed: модель ошиблась в формате ответа, повтор обычно помогает.
                var retriable = status == 429 || status >= 500 || (status == 400 && await IsBadJsonAsync(response, ct));
                if (retriable && attempt < _o.MaxRetries && delay <= MaxWait) { await Task.Delay(delay, ct); continue; }

                throw response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? new AiUnavailableException("The AI provider rejected the configured API key.")
                    : new AiFailedException($"The AI provider is temporarily unavailable (status {status}).");
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("AI {Feature} timed out (attempt {Attempt})", prompt.Feature, attempt + 1);
                if (attempt < _o.MaxRetries) continue;
                throw new AiFailedException("The AI provider did not respond in time.");
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning("AI {Feature} network error: {Type}", prompt.Feature, ex.GetType().Name);
                if (attempt < _o.MaxRetries) { await Task.Delay(TimeSpan.FromSeconds(1), ct); continue; }
                throw new AiFailedException("The AI provider is unreachable.");
            }
            catch (JsonException)
            {
                throw new AiFailedException("The AI provider returned an unreadable response.");
            }
        }
    }

    private static async Task<bool> IsBadJsonAsync(HttpResponseMessage response, CancellationToken ct) =>
        (await response.Content.ReadAsStringAsync(ct)).Contains("json_validate_failed", StringComparison.Ordinal);

    private sealed record Message(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string? Content);
    private sealed record ResponseFormat([property: JsonPropertyName("type")] string Type);
    private sealed record ChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] Message[] Messages,
        [property: JsonPropertyName("max_completion_tokens")] int MaxTokens,
        [property: JsonPropertyName("response_format")] ResponseFormat Format,
        [property: JsonPropertyName("reasoning_effort"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Effort);
    private sealed record ChatResponse(
        [property: JsonPropertyName("choices")] Choice[]? Choices,
        [property: JsonPropertyName("usage")] UsageInfo? Usage);
    private sealed record Choice(
        [property: JsonPropertyName("message")] Message? Message,
        [property: JsonPropertyName("finish_reason")] string? FinishReason);
    private sealed record UsageInfo(
        [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int CompletionTokens);
}
