namespace SkillProof.Api.Infrastructure;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var h = context.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        // Кнопке Google нужен домен страницы. Путь и параметры (например, ссылка сброса пароля) наружу не уходят.
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        h["Cache-Control"] = "no-store";
        return next(context);
    }
}
