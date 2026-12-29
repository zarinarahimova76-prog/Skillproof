namespace SkillProof.Application.Common.Exceptions;

/// <summary>Базовое исключение прикладного уровня; API преобразует его в ProblemDetails.</summary>
public abstract class AppException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class NotFoundException(string message = "Resource was not found.") : AppException(message, "not_found")
{
    public NotFoundException(string entity, object key) : this($"{entity} '{key}' was not found.") { }
}

public sealed class ForbiddenException(string message = "You do not have access to this resource.") : AppException(message, "forbidden");

public sealed class UnauthorizedAppException(string message = "Authentication failed.") : AppException(message, "unauthorized");

public sealed class ConflictException(string message) : AppException(message, "conflict");

/// <summary>Нарушение бизнес-правила (допустимый запрос, но действие в текущем состоянии невозможно).</summary>
public sealed class BusinessRuleException(string message) : AppException(message, "business_rule_violation");

/// <summary>Ошибки валидации с разбивкой по полям.</summary>
public sealed class ValidationFailedException : AppException
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationFailedException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.", "validation_failed") => Errors = errors;

    public ValidationFailedException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] }) { }
}

/// <summary>AI-функции недоступны (не задан ключ или отключены в конфигурации) — HTTP 503.</summary>
public sealed class AiUnavailableException(string message = "AI features are not configured on this server.") : AppException(message, "ai_unavailable");

/// <summary>Аккаунта Google на сайте ещё нет: нужно выбрать, кандидат это или работодатель — HTTP 422.</summary>
public sealed class AccountTypeRequiredException() : AppException("Choose an account type to finish registration.", "account_type_required");

/// <summary>Почта не настроена на сервере, письмо отправить нельзя — HTTP 503.</summary>
public sealed class EmailUnavailableException(string message = "Email delivery is not configured on this server.") : AppException(message, "email_unavailable");

/// <summary>Сбой при обращении к AI-провайдеру или некорректный ответ модели — HTTP 502.</summary>
public sealed class AiFailedException(string message) : AppException(message, "ai_failed");
