using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SkillProof.Application.Abstractions;
using SkillProof.Infrastructure.Services;

namespace SkillProof.UnitTests;

public class GoogleTokenVerifierTests
{
    private const string ClientId = "client.apps.googleusercontent.com";
    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "k1" };

    private sealed class Http(Func<string> body) : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls;
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body()) });
        }
    }

    private string Keys()
    {
        var p = _key.Rsa.ExportParameters(false);
        return JsonSerializer.Serialize(new { keys = new[] { new { kty = "RSA", use = "sig", alg = "RS256", kid = "k1", n = Base64UrlEncoder.Encode(p.Modulus), e = Base64UrlEncoder.Encode(p.Exponent) } } });
    }

    private GoogleTokenVerifier Create(Http http, string? clientId = ClientId) =>
        new(http, Options.Create(new AuthOptions { GoogleClientId = clientId }), TimeProvider.System, NullLogger<GoogleTokenVerifier>.Instance);

    private string Token(string audience = ClientId, string issuer = "https://accounts.google.com", string email = "a@gmail.com",
        bool verified = true, string? hd = null, int minutes = 30, SecurityKey? key = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = "42", ["email"] = email, ["email_verified"] = verified, ["given_name"] = "Анна" };
        if (hd is not null) claims["hd"] = hd;
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer, Audience = audience, Claims = claims,
            IssuedAt = DateTime.UtcNow.AddHours(-2), Expires = DateTime.UtcNow.AddMinutes(minutes),
            SigningCredentials = new SigningCredentials(key ?? _key, SecurityAlgorithms.RsaSha256)
        });
    }

    [Fact]
    public async Task AcceptsValidTokenAndCachesKeys()
    {
        var http = new Http(Keys);
        var verifier = Create(http);
        Assert.Equal(new GoogleIdentity("42", "a@gmail.com", true, "Анна", ""), await verifier.VerifyAsync(Token()));
        Assert.NotNull(await verifier.VerifyAsync(Token()));
        Assert.Equal(1, http.Calls);
    }

    [Theory]
    [InlineData("a@company.com", null, false)]
    [InlineData("a@company.com", "company.com", true)]
    public async Task KnowsWhoOwnsTheAddress(string email, string? hd, bool owns) =>
        Assert.Equal(owns, (await Create(new Http(Keys)).VerifyAsync(Token(email: email, hd: hd)))!.OwnsAddress);

    [Fact]
    public async Task RejectsBadTokens()
    {
        var verifier = Create(new Http(Keys));
        Assert.Null(await verifier.VerifyAsync("garbage"));
        Assert.Null(await verifier.VerifyAsync("a.b.c"));
        Assert.Null(await verifier.VerifyAsync(Token(audience: "other-app")));
        Assert.Null(await verifier.VerifyAsync(Token(issuer: "https://evil.test")));
        Assert.Null(await verifier.VerifyAsync(Token(minutes: -10)));
        Assert.Null(await verifier.VerifyAsync(Token(verified: false)));
        Assert.Null(await verifier.VerifyAsync(Token(key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "k1" })));
    }

    [Fact]
    public async Task IsDisabledWithoutClientId() => Assert.Null(await Create(new Http(Keys), null).VerifyAsync(Token()));
}
