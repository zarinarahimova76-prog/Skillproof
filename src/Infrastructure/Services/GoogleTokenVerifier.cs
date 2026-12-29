using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SkillProof.Application.Abstractions;

namespace SkillProof.Infrastructure.Services;

/// <summary>Проверяет ID-токен Google: подпись по открытым ключам Google, издателя, получателя (наш Client ID) и срок.</summary>
internal sealed class GoogleTokenVerifier(
    IHttpClientFactory httpFactory, IOptions<AuthOptions> options, TimeProvider clock, ILogger<GoogleTokenVerifier> logger) : IGoogleTokenVerifier
{
    public const string HttpClientName = "google";
    private const string KeysUrl = "https://www.googleapis.com/oauth2/v3/certs";
    private static readonly TimeSpan KeysLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan MinRefresh = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IList<SecurityKey> _keys = [];
    private DateTimeOffset _loadedAt = DateTimeOffset.MinValue;

    public async Task<GoogleIdentity?> VerifyAsync(string credential, CancellationToken ct = default)
    {
        var clientId = options.Value.GoogleClientId;
        if (string.IsNullOrWhiteSpace(clientId)) return null;

        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        if (!handler.CanReadToken(credential)) return null;

        string? kid;
        try { kid = handler.ReadJsonWebToken(credential).Kid; }
        catch (ArgumentException) { return null; }

        var result = await handler.ValidateTokenAsync(credential, new TokenValidationParameters
        {
            ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
            ValidAudience = clientId.Trim(),
            IssuerSigningKeys = await GetKeysAsync(kid, ct),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            LifetimeValidator = (notBefore, expires, _, p) =>
            {
                var now = clock.GetUtcNow().UtcDateTime;
                return expires is not null && expires.Value.Add(p.ClockSkew) > now && (notBefore is null || notBefore.Value.Subtract(p.ClockSkew) <= now);
            },
            ClockSkew = TimeSpan.FromMinutes(1)
        });
        if (!result.IsValid)
        {
            logger.LogInformation("Google token rejected: {Reason}", result.Exception?.GetType().Name);
            return null;
        }

        string? Claim(string name) => result.Claims.TryGetValue(name, out var v) ? v?.ToString() : null;
        var subject = Claim("sub");
        var email = Claim("email");
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email)) return null;
        if (!string.Equals(Claim("email_verified"), "true", StringComparison.OrdinalIgnoreCase)) return null;

        // Google отвечает за адрес, только если это Gmail или домен Google Workspace (claim hd).
        var ownsAddress = email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(Claim("hd"));
        return new GoogleIdentity(subject, email, ownsAddress, Claim("given_name") ?? Claim("name") ?? "", Claim("family_name") ?? "");
    }

    private async Task<IList<SecurityKey>> GetKeysAsync(string? kid, CancellationToken ct)
    {
        bool Fresh()
        {
            var age = clock.GetUtcNow() - _loadedAt;
            // Незнакомый ключ — возможно, Google сменил ключи; но не чаще раза в минуту.
            return age < KeysLifetime && (_keys.Any(k => k.KeyId == kid) || age < MinRefresh);
        }

        if (Fresh()) return _keys;
        await _lock.WaitAsync(ct);
        try
        {
            if (Fresh()) return _keys;
            var json = await httpFactory.CreateClient(HttpClientName).GetStringAsync(KeysUrl, ct);
            _keys = new JsonWebKeySet(json).GetSigningKeys();
            _loadedAt = clock.GetUtcNow();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to load Google signing keys"); // остаются прежние ключи, если они были
        }
        finally { _lock.Release(); }
        return _keys;
    }
}
