using System.Net;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Features.Auth;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class GoogleLoginTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly Scenario _s = new(factory);

    private string Person(string email, bool ownsAddress = true)
    {
        var id = Guid.NewGuid().ToString("N");
        factory.Google.People[id] = new GoogleIdentity(id, email, ownsAddress, "Мария", "");
        return id;
    }

    private static string NewEmail() => $"g-{Guid.NewGuid():N}@gmail.com";

    private Task<HttpResponseMessage> Login(string credential, string? type = null) =>
        _s.Anonymous().PostJson("auth/google", new GoogleLoginRequest(credential, type));

    [Fact]
    public async Task InvalidTokenIsRejected() => await (await Login("unknown")).Problem(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task UnknownAccountTypeIsRejected() =>
        await (await Login(Person(NewEmail()), "admin")).Problem(HttpStatusCode.BadRequest);

    [Theory]
    [InlineData("candidate", "Candidate")]
    [InlineData("employer", "Employer")]
    public async Task FirstLoginAsksForTypeThenCreatesAccount(string type, string role)
    {
        var email = NewEmail();
        var credential = Person(email);
        var problem = await (await Login(credential)).Problem(HttpStatusCode.UnprocessableEntity);
        Assert.Equal("account_type_required", problem.GetProperty("code").GetString());

        var created = await (await Login(credential, type)).Expect<AuthResponse>();
        Assert.Equal(email, created.User.Email);
        Assert.Equal([role], created.User.Roles);
        Assert.True(created.User.EmailConfirmed);
        Assert.Equal(type == "candidate", created.User.CandidateProfileId is not null);
        Assert.Equal(type == "employer", created.User.EmployerProfileId is not null);

        // Повторный вход: тот же аккаунт, тип уже не нужен и роль не меняет.
        var again = await (await Login(credential, "employer")).Expect<AuthResponse>();
        Assert.Equal(created.User.Id, again.User.Id);
        Assert.Equal([role], again.User.Roles);
    }

    [Fact]
    public async Task ConfirmedAccountIsLinkedAndKeepsPassword()
    {
        var user = await _s.RegisterAsync("candidate", NewEmail());
        var response = await (await Login(Person(user.Email))).Expect<AuthResponse>();
        Assert.Equal(user.Me.Id, response.User.Id);
        await _s.LoginAsync(user.Email, Scenario.Password);
    }

    [Fact]
    public async Task UnconfirmedAccountPasswordStopsWorkingAfterOwnerSignsIn()
    {
        var email = NewEmail();
        var anon = _s.Anonymous();
        await (await anon.PostJson("auth/register/candidate", new RegisterRequest(email, Scenario.Password, "Bad", "Actor"))).Expect(HttpStatusCode.Created);

        var response = await (await Login(Person(email))).Expect<AuthResponse>();
        Assert.True(response.User.EmailConfirmed);
        await (await anon.PostJson("auth/login", new LoginRequest(email, Scenario.Password))).Expect(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AddressNotOwnedByGoogleIsNotLinkedToExistingAccount()
    {
        var user = await _s.RegisterCandidateAsync();
        await (await Login(Person(user.Email, ownsAddress: false))).Problem(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ConfigDoesNotOfferGoogleWithoutClientId()
    {
        var config = await (await _s.Anonymous().GetV("auth/config")).Expect<AuthConfigDto>();
        Assert.Null(config.GoogleClientId);
    }
}
