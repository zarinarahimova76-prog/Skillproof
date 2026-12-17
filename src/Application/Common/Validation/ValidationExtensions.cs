using FluentValidation;

namespace SkillProof.Application.Common.Validation;

public static class ValidationExtensions
{
    public static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    /// <summary>Необязательный http(s) URL (защита от javascript:, file: и т.п.).</summary>
    public static IRuleBuilderOptions<T, string?> OptionalHttpUrl<T>(this IRuleBuilder<T, string?> rule, int max = 500) =>
        rule.MaximumLength(max).Must(v => string.IsNullOrWhiteSpace(v) || IsHttpUrl(v))
            .WithMessage("'{PropertyName}' must be a valid http(s) URL.");

    public static IRuleBuilderOptions<T, string?> OptionalCurrency<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => string.IsNullOrEmpty(v) || (v.Length == 3 && v.All(char.IsLetter)))
            .WithMessage("'{PropertyName}' must be a 3-letter ISO currency code.");
}
