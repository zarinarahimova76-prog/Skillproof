using System.ComponentModel.DataAnnotations;

namespace SkillProof.Infrastructure.Services;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    [Required] public string Issuer { get; set; } = "SkillProof";
    [Required] public string Audience { get; set; } = "SkillProof.Clients";
    /// <summary>Секрет подписи (минимум 32 символа). Задаётся только через окружение / user-secrets.</summary>
    [Required, MinLength(32)] public string SigningKey { get; set; } = string.Empty;
    [Range(1, 1440)] public int AccessTokenMinutes { get; set; } = 15;
}

public sealed class SmtpOptions
{
    public const string Section = "Smtp";
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? User { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "no-reply@skillproof.local";
    public bool UseSsl { get; set; } = true;
}

/// <summary>Brevo: отправка писем по HTTPS. Ключ задаётся только через окружение (Brevo__ApiKey).</summary>
public sealed class BrevoOptions
{
    public const string Section = "Brevo";
    public string? ApiKey { get; set; }
    /// <summary>Адрес отправителя, подтверждённый в Brevo.</summary>
    public string? FromEmail { get; set; }
    public string FromName { get; set; } = "SkillProof";
    public string BaseUrl { get; set; } = "https://api.brevo.com/";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(FromEmail);
}

public sealed class EmailOptions
{
    public const string Section = "Email";
    /// <summary>Писать текст писем в журнал, если почта не настроена. Только для локального запуска: в письмах есть ссылки для входа.</summary>
    public bool LogBodies { get; set; }
}

public sealed class FileStorageOptions
{
    public const string Section = "FileStorage";
    public string RootPath { get; set; } = "uploads";
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
}

public sealed class DatabaseOptions
{
    public const string Section = "Database";
    /// <summary>Migrate (по умолчанию) | EnsureCreated (только для тестов) | None.</summary>
    public string Initialization { get; set; } = "Migrate";
}

public sealed class BootstrapOptions
{
    public const string Section = "Bootstrap";
    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }
    /// <summary>Один раз добавить стартовый каталог заданий, навыков и профессий.</summary>
    public bool StarterTasks { get; set; } = true;
}

/// <summary>Claude API (Anthropic). Ключ задаётся только через конфигурацию окружения (Anthropic__ApiKey).</summary>
public sealed class AnthropicOptions
{
    public const string Section = "Anthropic";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-sonnet-5-5";
    /// <summary>Глубина размышлений (low/medium/high). Пусто — значение модели по умолчанию.</summary>
    public string? Effort { get; set; } = "medium";
    public string BaseUrl { get; set; } = "https://api.anthropic.com/";
    public int TimeoutSeconds { get; set; } = 120;
    public int MaxRetries { get; set; } = 1;
}

/// <summary>Groq: бесплатный тариф, открытые модели. Если ключ задан, используется вместо Claude (Groq__ApiKey).</summary>
public sealed class GroqOptions
{
    public const string Section = "Groq";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "openai/gpt-oss-120b";
    /// <summary>Глубина размышлений (low/medium/high). Пусто — значение модели по умолчанию.</summary>
    public string? Effort { get; set; } = "low";
    public string BaseUrl { get; set; } = "https://api.groq.com/";
    public int TimeoutSeconds { get; set; } = 60;
    public int MaxRetries { get; set; } = 1;
    /// <summary>Вместе с ответом запрос должен уложиться в лимит тарифа (8000 токенов в минуту на бесплатном).</summary>
    public int MaxInputChars { get; set; } = 10_000;
    public int MaxOutputTokens { get; set; } = 3500;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
