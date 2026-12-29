using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Features.Auth;
using SkillProof.Infrastructure;
using SkillProof.Infrastructure.Services;

namespace SkillProof.UnitTests;

public class EmailTests
{
    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request, await request.Content!.ReadAsStringAsync(ct)));
            return respond();
        }
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Text)> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> format) =>
            Lines.Add((level, format(state, ex)));
    }

    private static BrevoEmailSender Brevo(StubHandler handler, ListLogger<BrevoEmailSender> log) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://mail.test/") },
            Options.Create(new BrevoOptions { ApiKey = "test-key", FromEmail = "from@test.com" }), log);

    [Fact]
    public async Task BrevoSendsExpectedRequest()
    {
        var handler = new StubHandler(() => new HttpResponseMessage(HttpStatusCode.Created));
        var log = new ListLogger<BrevoEmailSender>();
        await Brevo(handler, log).SendAsync("to@test.com", "Тема", "<p>Текст</p>");

        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal("https://mail.test/v3/smtp/email", request.RequestUri!.ToString());
        Assert.Equal("test-key", request.Headers.GetValues("api-key").Single());
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal("from@test.com", json.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("to@test.com", json.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal("Тема", json.GetProperty("subject").GetString());
        Assert.Equal("<p>Текст</p>", json.GetProperty("htmlContent").GetString());
        Assert.Empty(log.Lines);
    }

    [Fact]
    public async Task BrevoFailureIsLoggedWithoutSecretsAndDoesNotThrow()
    {
        var log = new ListLogger<BrevoEmailSender>();
        await Brevo(new StubHandler(() => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("Key not found") }), log)
            .SendAsync("to@test.com", "Тема", "secret-link");
        await Brevo(new StubHandler(() => throw new HttpRequestException("offline")), log).SendAsync("to@test.com", "Тема", "secret-link");

        Assert.Equal(2, log.Lines.Count);
        Assert.All(log.Lines, l => Assert.Equal(LogLevel.Error, l.Level));
        Assert.DoesNotContain(log.Lines, l => l.Text.Contains("secret-link") || l.Text.Contains("test-key"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BodyIsLoggedOnlyWhenAllowed(bool allowed)
    {
        var log = new ListLogger<LoggingEmailSender>();
        var sender = new LoggingEmailSender(Options.Create(new EmailOptions { LogBodies = allowed }), log);
        await sender.SendAsync("to@test.com", "Тема", "secret-link");

        Assert.Equal(allowed, sender.CanDeliver);
        Assert.Equal(allowed, Assert.Single(log.Lines).Text.Contains("secret-link"));
    }

    [Theory]
    [InlineData("", "", "", typeof(LoggingEmailSender))]
    [InlineData("key", "", "", typeof(LoggingEmailSender))]
    [InlineData("", "", "smtp.test", typeof(SmtpEmailSender))]
    [InlineData("key", "from@test.com", "smtp.test", typeof(BrevoEmailSender))]
    public void SenderIsChosenByConfiguration(string key, string from, string smtp, Type expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=unused",
            ["Brevo:ApiKey"] = key, ["Brevo:FromEmail"] = from, ["Smtp:Host"] = smtp
        }).Build();
        using var provider = new ServiceCollection().AddLogging().AddInfrastructure(config).BuildServiceProvider();
        Assert.IsType(expected, provider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public void LinkIsEncodedInEmailBody()
    {
        var html = AuthEmails.Reset("https://site.test/reset-password?email=a%40b.c&token=x\"><script>");
        Assert.Contains("email=a%40b.c&amp;token=x&quot;&gt;&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
    }
}
