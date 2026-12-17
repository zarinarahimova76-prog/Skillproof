namespace SkillProof.Application.Abstractions;

/// <param name="Feature">Имя функции для логов и метрик (без персональных данных).</param>
/// <param name="System">Системная инструкция (доверенный текст).</param>
/// <param name="User">Пользовательская часть: данные, которые модель должна только анализировать.</param>
public sealed record AiPrompt(string Feature, string System, string User, int MaxTokens = 2000);

/// <summary>Единственная точка обращения к LLM. Все AI-вызовы идут только через backend.</summary>
public interface IAiService
{
    /// <summary>false — API-ключ не задан; AI-эндпоинты отвечают 503.</summary>
    bool IsConfigured { get; }

    /// <summary>Возвращает текст ответа модели (ожидается один JSON-объект). Бросает AiUnavailableException / AiFailedException.</summary>
    Task<string> CompleteAsync(AiPrompt prompt, CancellationToken ct);
}
