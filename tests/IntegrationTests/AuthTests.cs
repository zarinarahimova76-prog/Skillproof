using System.Net;
using System.Text.RegularExpressions;
using SkillProof.Application.Features.Auth;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    [Fact]
    public async Task HealthEndpointsAreAnonymousAndHealthy()
    {
        var client = factory.CreateClient();
        await (await client.GetAsync("/health/live")).Expect(HttpStatusCode.OK);
        await (await client.GetAsync("/health/ready")).Expect(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SwaggerDocumentIsGeneratedForV1()
    {
        var json = await factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("/api/v1/auth/login", json);
        Assert.Contains("/api/v1/candidates", json);
        Assert.Contains("/api/v1/vacancies/{id}/applications", json);
    }

    [Fact]
    public async Task CandidateRegistrationRequiresEmailConfirmationBeforeLogin()
    {
        var anon = _s.Anonymous();
        var email = $"new-{Guid.NewGuid():N}@test.com";
        await (await anon.PostJson("auth/register/candidate", new RegisterRequest(email, Scenario.Password, "Ann", "Lee")))
            .Expect<RegisterResponse>(HttpStatusCode.Created);

        // До подтверждения вход запрещён.
        var denied = await anon.PostJson("auth/login", new LoginRequest(email, Scenario.Password));
        var problem = await denied.Problem(HttpStatusCode.Unauthorized);
        Assert.Equal("unauthorized", problem.GetProperty("code").GetString());

        var userId = Guid.Parse(factory.Emails.LinkValue(email, "подтвердите", "userId"));
        var token = factory.Emails.LinkValue(email, "подтвердите", "token");

        // Неверный токен отклоняется, верный — принимается.
        await (await anon.PostJson("auth/confirm-email", new ConfirmEmailRequest(userId, "bad-token"))).Problem(HttpStatusCode.UnprocessableEntity);
        await (await anon.PostJson("auth/confirm-email", new ConfirmEmailRequest(userId, token))).Expect(HttpStatusCode.NoContent);

        var user = await _s.LoginAsync(email, Scenario.Password);
        var me = await (await user.Client.GetV("auth/me")).Expect<CurrentUserDto>();
        Assert.Equal(email, me.Email);
        Assert.Equal(["Candidate"], me.Roles);
        Assert.NotNull(me.CandidateProfileId);
        Assert.Null(me.EmployerProfileId);
    }

    [Fact]
    public async Task EmployerRegistrationCreatesEmployerProfileAndRole()
    {
        var employer = await _s.RegisterEmployerAsync();
        Assert.Equal(["Employer"], employer.Me.Roles);
        Assert.NotNull(employer.Me.EmployerProfileId);
        Assert.Null(employer.Me.CandidateProfileId);
    }

    [Fact]
    public async Task DuplicateEmailIsRejectedWithConflict()
    {
        var user = await _s.RegisterCandidateAsync();
        var again = await _s.Anonymous().PostJson("auth/register/employer", new RegisterRequest(user.Email.ToUpper(), Scenario.Password, "A", "B"));
        var p = await again.Problem(HttpStatusCode.Conflict);
        Assert.Equal("conflict", p.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("weak")]
    [InlineData("alllowercase1")]
    [InlineData("NoDigitsAtAll")]
    public async Task WeakPasswordReturnsFieldValidationErrors(string password)
    {
        var r = await _s.Anonymous().PostJson("auth/register/candidate", new RegisterRequest($"w-{Guid.NewGuid():N}@test.com", password, "A", "B"));
        var p = await r.Problem(HttpStatusCode.BadRequest);
        Assert.Equal("validation_failed", p.GetProperty("code").GetString());
        Assert.True(p.GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task MalformedJsonReturnsProblemDetails()
    {
        var content = new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json");
        var r = await _s.Anonymous().PostAsync(HttpExtensions.V + "auth/login", content);
        await r.Problem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WrongPasswordIsRejectedAndAccountLocksAfterRepeatedFailures()
    {
        var user = await _s.RegisterCandidateAsync();
        var anon = _s.Anonymous();
        for (var i = 0; i < 5; i++)
            await (await anon.PostJson("auth/login", new LoginRequest(user.Email, "Wrong-Passw0rd"))).Expect(HttpStatusCode.Unauthorized);

        // Даже верный пароль не пускает: аккаунт временно заблокирован.
        var locked = await anon.PostJson("auth/login", new LoginRequest(user.Email, Scenario.Password));
        var p = await locked.Problem(HttpStatusCode.Unauthorized);
        Assert.Contains("locked", p.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UnknownUserGetsSameErrorAsWrongPassword()
    {
        var anon = _s.Anonymous();
        var user = await _s.RegisterCandidateAsync();
        var a = await (await anon.PostJson("auth/login", new LoginRequest("nobody@test.com", "Whatever1x"))).Problem(HttpStatusCode.Unauthorized);
        var b = await (await anon.PostJson("auth/login", new LoginRequest(user.Email, "Whatever1x"))).Problem(HttpStatusCode.Unauthorized);
        Assert.Equal(a.GetProperty("detail").GetString(), b.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task RefreshTokenIsRotatedAndReuseRevokesTheWholeFamily()
    {
        var user = await _s.RegisterCandidateAsync();
        var anon = _s.Anonymous();
        var first = user.Tokens.RefreshToken;

        var second = await (await anon.PostJson("auth/refresh", new RefreshRequest(first))).Expect<AuthResponse>();
        Assert.NotEqual(first, second.RefreshToken);
        Assert.NotEmpty(second.AccessToken);

        // Повторное использование старого токена = подозрение на кражу.
        await (await anon.PostJson("auth/refresh", new RefreshRequest(first))).Expect(HttpStatusCode.Unauthorized);
        // Новый токен из той же цепочки тоже отозван.
        await (await anon.PostJson("auth/refresh", new RefreshRequest(second.RefreshToken))).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LogoutRevokesRefreshToken()
    {
        var user = await _s.RegisterCandidateAsync();
        await (await user.Client.PostJson("auth/logout", new LogoutRequest(user.Tokens.RefreshToken))).Expect(HttpStatusCode.NoContent);
        await (await _s.Anonymous().PostJson("auth/refresh", new RefreshRequest(user.Tokens.RefreshToken))).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LogoutAllRevokesEverySession()
    {
        var user = await _s.RegisterCandidateAsync();
        var second = await _s.LoginAsync(user.Email, Scenario.Password);
        await (await user.Client.PostEmpty("auth/logout-all")).Expect(HttpStatusCode.NoContent);
        var anon = _s.Anonymous();
        await (await anon.PostJson("auth/refresh", new RefreshRequest(user.Tokens.RefreshToken))).Expect(HttpStatusCode.Unauthorized);
        await (await anon.PostJson("auth/refresh", new RefreshRequest(second.Tokens.RefreshToken))).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AnotherUsersRefreshTokenCannotBeRevokedViaLogout()
    {
        var a = await _s.RegisterCandidateAsync();
        var b = await _s.RegisterCandidateAsync();
        await (await b.Client.PostJson("auth/logout", new LogoutRequest(a.Tokens.RefreshToken))).Expect(HttpStatusCode.NoContent);
        // Токен пользователя A остался рабочим.
        await (await _s.Anonymous().PostJson("auth/refresh", new RefreshRequest(a.Tokens.RefreshToken))).Expect<AuthResponse>();
    }

    [Fact]
    public async Task PasswordResetFlowChangesPasswordAndRevokesSessions()
    {
        var user = await _s.RegisterCandidateAsync();
        var anon = _s.Anonymous();
        await (await anon.PostJson("auth/forgot-password", new EmailRequest(user.Email))).Expect(HttpStatusCode.Accepted);
        // Для несуществующего адреса ответ тот же (нет перечисления аккаунтов).
        await (await anon.PostJson("auth/forgot-password", new EmailRequest("ghost@test.com"))).Expect(HttpStatusCode.Accepted);

        var token = factory.Emails.LinkValue(user.Email, "сброс", "token");
        const string newPassword = "Brand-New-Passw0rd";
        await (await anon.PostJson("auth/reset-password", new ResetPasswordRequest(user.Email, token, newPassword))).Expect(HttpStatusCode.NoContent);

        await (await anon.PostJson("auth/login", new LoginRequest(user.Email, Scenario.Password))).Expect(HttpStatusCode.Unauthorized);
        await _s.LoginAsync(user.Email, newPassword);
        await (await anon.PostJson("auth/refresh", new RefreshRequest(user.Tokens.RefreshToken))).Expect(HttpStatusCode.Unauthorized);
        // Токен одноразовый.
        await (await anon.PostJson("auth/reset-password", new ResetPasswordRequest(user.Email, token, "Another-Passw0rd"))).Expect(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task ForgotPasswordReportsWhenEmailIsNotConfigured()
    {
        var user = await _s.RegisterCandidateAsync();
        factory.Emails.CanDeliver = false;
        try
        {
            // Ответ одинаков для существующего и чужого адреса.
            foreach (var address in new[] { user.Email, "ghost@test.com" })
            {
                var problem = await (await _s.Anonymous().PostJson("auth/forgot-password", new EmailRequest(address))).Problem(HttpStatusCode.ServiceUnavailable);
                Assert.Equal("email_unavailable", problem.GetProperty("code").GetString());
            }
        }
        finally { factory.Emails.CanDeliver = true; }
    }

    [Fact]
    public async Task ChangePasswordRequiresCurrentPassword()
    {
        var user = await _s.RegisterCandidateAsync();
        var bad = await user.Client.PostJson("auth/change-password", new ChangePasswordRequest("Wrong-Passw0rd", "Brand-New-Passw0rd"));
        var p = await bad.Problem(HttpStatusCode.BadRequest);
        Assert.True(p.GetProperty("errors").TryGetProperty("CurrentPassword", out _) || p.GetProperty("errors").EnumerateObject().Any());

        await (await user.Client.PostJson("auth/change-password", new ChangePasswordRequest(Scenario.Password, "Brand-New-Passw0rd"))).Expect(HttpStatusCode.NoContent);
        await _s.LoginAsync(user.Email, "Brand-New-Passw0rd");
        await (await _s.Anonymous().PostJson("auth/refresh", new RefreshRequest(user.Tokens.RefreshToken))).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ResendConfirmationSendsNewMailOnlyForUnconfirmedAccounts()
    {
        var anon = _s.Anonymous();
        var email = $"rc-{Guid.NewGuid():N}@test.com";
        await (await anon.PostJson("auth/register/candidate", new RegisterRequest(email, Scenario.Password, "A", "B"))).Expect<RegisterResponse>(HttpStatusCode.Created);
        Assert.Equal(1, factory.Emails.Count(email));
        await (await anon.PostJson("auth/resend-confirmation", new EmailRequest(email))).Expect(HttpStatusCode.Accepted);
        Assert.Equal(2, factory.Emails.Count(email));

        var confirmed = await _s.RegisterCandidateAsync();
        var before = factory.Emails.Count(confirmed.Email);
        await (await anon.PostJson("auth/resend-confirmation", new EmailRequest(confirmed.Email))).Expect(HttpStatusCode.Accepted);
        Assert.Equal(before, factory.Emails.Count(confirmed.Email));
    }

    [Fact]
    public async Task ProtectedEndpointsRequireAuthentication()
    {
        var anon = _s.Anonymous();
        foreach (var url in new[] { "auth/me", "skills", "tasks", "vacancies", "notifications", "candidates/me", "professions" })
            await (await anon.GetV(url)).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TamperedOrGarbageTokenIsRejected()
    {
        var client = _s.Anonymous();
        client.Bearer("not.a.jwt");
        await (await client.GetV("auth/me")).Expect(HttpStatusCode.Unauthorized);

        var user = await _s.RegisterCandidateAsync();
        var parts = user.Tokens.AccessToken.Split('.');
        client.Bearer($"{parts[0]}.{parts[1]}.{new string('A', parts[2].Length)}");
        await (await client.GetV("auth/me")).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task NotFoundUsesProblemDetailsFormat()
    {
        var user = await _s.RegisterCandidateAsync();
        var p = await (await user.Client.GetV($"skills/{Guid.NewGuid()}")).Problem(HttpStatusCode.NotFound);
        Assert.Equal("not_found", p.GetProperty("code").GetString());
        Assert.Equal(404, p.GetProperty("status").GetInt32());
    }
}

public class RateLimitTests(StrictRateLimitFactory factory) : IClassFixture<StrictRateLimitFactory>
{
    [Fact]
    public async Task AuthEndpointsAreRateLimited()
    {
        var client = factory.CreateClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
            statuses.Add((await client.PostJson("auth/login", new LoginRequest("nobody@test.com", "Whatever1x"))).StatusCode);

        Assert.Equal(3, statuses.Count(s => s == HttpStatusCode.Unauthorized));
        Assert.Equal(3, statuses.Count(s => s == HttpStatusCode.TooManyRequests));
    }
}
