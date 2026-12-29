using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Common.Exceptions;

namespace SkillProof.Api.Infrastructure;

/// <summary>Единый формат ошибок: RFC 7807 ProblemDetails (+ поле errors для валидации и code).</summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var (status, title, code) = ex switch
        {
            NotFoundException => (404, "Resource not found", "not_found"),
            ForbiddenException => (403, "Forbidden", "forbidden"),
            UnauthorizedAppException => (401, "Unauthorized", "unauthorized"),
            ConflictException => (409, "Conflict", "conflict"),
            BusinessRuleException => (422, "Business rule violation", "business_rule_violation"),
            AiUnavailableException => (503, "AI unavailable", "ai_unavailable"),
            AccountTypeRequiredException => (422, "Account type required", "account_type_required"),
            EmailUnavailableException => (503, "Email unavailable", "email_unavailable"),
            AiFailedException => (502, "AI request failed", "ai_failed"),
            ValidationFailedException => (400, "Validation failed", "validation_failed"),
            DbUpdateConcurrencyException => (409, "Concurrency conflict", "concurrency_conflict"),
            BadHttpRequestException => (400, "Bad request", "bad_request"),
            OperationCanceledException => (499, "Request cancelled", "cancelled"),
            _ => (500, "Internal server error", "internal_error")
        };

        if (status == 500) logger.LogError(ex, "Unhandled exception for {Method} {Path}", http.Request.Method, http.Request.Path);
        else if (status != 499) logger.LogInformation("Handled {Code}: {Message}", code, ex.Message);

        http.Response.StatusCode = status;
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            // Для 500 детали внутренних ошибок клиенту не отдаются.
            Detail = status == 500 ? "An unexpected error occurred." : ex is BadHttpRequestException ? "Malformed request." : ex.Message,
            Instance = http.Request.Path
        };
        problem.Extensions["code"] = code;
        if (ex is ValidationFailedException vf) problem.Extensions["errors"] = vf.Errors;

        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem, Exception = ex });
    }
}

/// <summary>Запускает FluentValidation для всех аргументов действия (тела запросов и query-объекты).</summary>
public sealed class FluentValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, List<string>>();
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (services.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                var key = ToCamelCase(failure.PropertyName);
                if (!errors.TryGetValue(key, out var list)) errors[key] = list = [];
                list.Add(failure.ErrorMessage);
            }
        }

        if (errors.Count > 0)
            throw new ValidationFailedException(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));

        await next();
    }

    private static string ToCamelCase(string path) =>
        string.Join('.', path.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
}
