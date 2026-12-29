using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;

namespace SkillProof.Infrastructure.Services;

/// <summary>Клиент Claude API (Messages). В логи попадают только имя функции, длительность, статус и расход токенов — без содержимого.</summary>
internal sealed class AnthropicAiService(HttpClient http, IOptions<AnthropicOptions> options, ILogger<AnthropicAiService> logger) : IAiService
{
    private const int ThinkingReserve = 12_000;
    private readonly AnthropicOptions _o = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_o.ApiKey);

    public async Task<string> CompleteAsync(AiPrompt prompt, CancellationToken ct)
    {
        if (!IsConfigured) throw new AiUnavailableException();

        // max_tokens включает и размышления модели: без запаса ответ обрывается на середине JSON.
        var effort = string.IsNullOrWhiteSpace(_o.Effort) ? null : new OutputConfig(_o.Effort);
        var body = new MessagesRequest(_o.Model, prompt.MaxTokens + ThinkingReserve, prompt.System, [new Message("user", prompt.User)], effort);
        var started = DateTime.UtcNow;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages") { Content = JsonContent.Create(body) };
                request.Headers.Add("x-api-key", _o.ApiKey);
                request.Headers.Add("anthropic-version", "2023-06-01");
                using var response = await http.SendAsync(request, ct);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<MessagesResponse>(ct)
                                 ?? throw new AiFailedException("The AI provider returned an empty response.");
                    var text = string.Concat(result.Content?.Where(c => c.Type == "text").Select(c => c.Text) ?? []);
                    logger.LogInformation("AI {Feature} ok in {Ms} ms, tokens in/out: {In}/{Out}", prompt.Feature,
                        (int)(DateTime.UtcNow - started).TotalMilliseconds, result.Usage?.InputTokens, result.Usage?.OutputTokens);
                    if (result.StopReason is "refusal" or "max_tokens")
                    {
                        logger.LogWarning("AI {Feature} stopped: {Reason}", prompt.Feature, result.StopReason);
                        throw new AiFailedException("The AI provider could not finish the answer.");
                    }
                    if (string.IsNullOrWhiteSpace(text)) throw new AiFailedException("The AI provider returned an empty response.");
                    return text;
                }

                var retriable = response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable
                                or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout || (int)response.StatusCode == 529;
                logger.LogWarning("AI {Feature} provider status {Status} (attempt {Attempt})", prompt.Feature, (int)response.StatusCode, attempt + 1);
                if (retriable && attempt < _o.MaxRetries) { await Task.Delay(TimeSpan.FromSeconds(1 + attempt), ct); continue; }

                throw response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? new AiUnavailableException("The AI provider rejected the configured API key.")
                    : new AiFailedException($"The AI provider is temporarily unavailable (status {(int)response.StatusCode}).");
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
        }
    }

    private sealed record Message(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record MessagesRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("max_tokens")] int MaxTokens,
        [property: JsonPropertyName("system")] string System,
        [property: JsonPropertyName("messages")] Message[] Messages,
        [property: JsonPropertyName("output_config"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OutputConfig? OutputConfig);
    private sealed record OutputConfig([property: JsonPropertyName("effort")] string Effort);

    private sealed record MessagesResponse(
        [property: JsonPropertyName("content")] ContentBlock[]? Content,
        [property: JsonPropertyName("stop_reason")] string? StopReason,
        [property: JsonPropertyName("usage")] UsageInfo? Usage);
    private sealed record ContentBlock(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("text")] string? Text);
    private sealed record UsageInfo(
        [property: JsonPropertyName("input_tokens")] int InputTokens,
        [property: JsonPropertyName("output_tokens")] int OutputTokens);
}
