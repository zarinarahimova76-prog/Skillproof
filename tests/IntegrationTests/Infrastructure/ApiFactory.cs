using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkillProof.Application.Abstractions;
using SkillProof.Infrastructure.Persistence;

namespace SkillProof.IntegrationTests.Infrastructure;

/// <summary>Управляемые часы: позволяют проверять сроки заданий без ожидания.</summary>
public sealed class AdjustableClock : TimeProvider
{
    private TimeSpan _offset = TimeSpan.Zero;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + _offset;
    public void Advance(TimeSpan by) => _offset += by;
}

public sealed class CapturingEmailSender : IEmailSender
{
    public sealed record Mail(string To, string Subject, string Body);
    private readonly ConcurrentQueue<Mail> _mails = new();

    public bool CanDeliver { get; set; } = true;

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        _mails.Enqueue(new Mail(to, subject, htmlBody));
        return Task.CompletedTask;
    }

    public Mail Last(string to, string subjectPart) =>
        _mails.Reverse().First(m => m.To.Equals(to, StringComparison.OrdinalIgnoreCase) && m.Subject.Contains(subjectPart));

    /// <summary>Параметр ссылки из письма: проверяется то, что реально получит человек.</summary>
    public string LinkValue(string to, string subjectPart, string name)
    {
        var href = System.Net.WebUtility.HtmlDecode(
            System.Text.RegularExpressions.Regex.Match(Last(to, subjectPart).Body, "href=\"([^\"]+)\"").Groups[1].Value);
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(href).Query)[name].Single()!;
    }

    public int Count(string to) => _mails.Count(m => m.To.Equals(to, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Вместо Google: «токен» — это ключ заранее заданной личности.</summary>
public sealed class FakeGoogleVerifier : IGoogleTokenVerifier
{
    public ConcurrentDictionary<string, GoogleIdentity> People { get; } = new();
    public Task<GoogleIdentity?> VerifyAsync(string credential, CancellationToken ct = default) =>
        Task.FromResult(People.GetValueOrDefault(credential));
}

/// <summary>
/// Тестовый хост API. По умолчанию БД — SQLite in-memory (схема создаётся из модели EF).
/// Если задана переменная окружения TEST_POSTGRES_CONNECTION — тесты идут против настоящего PostgreSQL
/// с применением миграций.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@skillproof.test";
    public const string AdminPassword = "Adm1n-Test-Pass";
    public const string TestSigningKey = "integration-tests-signing-key-0123456789-abcdef";

    private readonly SqliteConnection? _connection;
    private readonly string? _adminPostgres = Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION");
    private readonly string? _dbName;
    private readonly string? _postgres;
    private readonly string _uploads = Path.Combine(Path.GetTempPath(), "skillproof-it-" + Guid.NewGuid().ToString("N"));

    public CapturingEmailSender Emails { get; } = new();
    public FakeGoogleVerifier Google { get; } = new();
    public FakeAiService Ai { get; } = new();
    public AdjustableClock Clock { get; } = new();
    public bool UsesPostgres => _postgres is not null;

    public ApiFactory()
    {
        if (_adminPostgres is not null)
        {
            // Каждый экземпляр фабрики получает собственную БД: тестовые классы выполняются параллельно.
            _dbName = "skillproof_it_" + Guid.NewGuid().ToString("N");
            using (var admin = new Npgsql.NpgsqlConnection(_adminPostgres))
            {
                admin.Open();
                using var cmd = admin.CreateCommand();
                cmd.CommandText = $"CREATE DATABASE \"{_dbName}\"";
                cmd.ExecuteNonQuery();
            }
            _postgres = new Npgsql.NpgsqlConnectionStringBuilder(_adminPostgres) { Database = _dbName }.ConnectionString;
        }
        else
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
        }
    }

    protected virtual Dictionary<string, string> Settings() => new()
    {
        ["RateLimiting:AuthPerMinute"] = "100000",
        ["RateLimiting:GlobalPerMinute"] = "100000",
        ["RateLimiting:UploadPerMinute"] = "100000",
        ["RateLimiting:AiPerMinute"] = "100000",
        ["RateLimiting:AiPerDay"] = "100000"
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:Postgres"] = _postgres ?? "Host=unused;Database=unused",
            ["Jwt:SigningKey"] = TestSigningKey,
            ["Database:Initialization"] = _postgres is null ? "EnsureCreated" : "Migrate",
            ["Auth:RequireConfirmedEmail"] = "true",
            ["FileStorage:RootPath"] = _uploads,
            ["Swagger:Enabled"] = "true",
            ["Bootstrap:AdminEmail"] = AdminEmail,
            ["Bootstrap:AdminPassword"] = AdminPassword,
            ["Bootstrap:StarterTasks"] = "false",
            ["Serilog:MinimumLevel:Default"] = "Warning"
        };
        foreach (var (k, v) in Settings()) settings[k] = v;
        foreach (var (k, v) in settings) builder.UseSetting(k, v);

        builder.ConfigureServices(services =>
        {
            if (_connection is not null)
            {
                foreach (var d in services.Where(d => d.ServiceType.IsGenericType
                             && d.ServiceType.GetGenericArguments().Contains(typeof(AppDbContext))).ToList())
                    services.Remove(d);
                services.AddDbContext<AppDbContext>(o => o.UseSqlite(_connection));
            }
            foreach (var d in services.Where(d => d.ServiceType == typeof(IEmailSender)).ToList()) services.Remove(d);
            services.AddSingleton<IEmailSender>(Emails);
            services.AddSingleton<IGoogleTokenVerifier>(Google);
            foreach (var d in services.Where(d => d.ServiceType == typeof(SkillProof.Application.Abstractions.IAiService)).ToList()) services.Remove(d);
            services.AddSingleton<SkillProof.Application.Abstractions.IAiService>(Ai);
            foreach (var d in services.Where(d => d.ServiceType == typeof(TimeProvider)).ToList()) services.Remove(d);
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection?.Dispose();
            if (_dbName is not null)
            {
                Npgsql.NpgsqlConnection.ClearAllPools();
                using var admin = new Npgsql.NpgsqlConnection(_adminPostgres);
                admin.Open();
                using var cmd = admin.CreateCommand();
                cmd.CommandText = $"DROP DATABASE IF EXISTS \"{_dbName}\" WITH (FORCE)";
                cmd.ExecuteNonQuery();
            }
            if (Directory.Exists(_uploads)) Directory.Delete(_uploads, true);
        }
    }
}

/// <summary>Управляемая подмена AI-провайдера: запоминает промпты и отдаёт заранее заданный ответ.</summary>
public sealed class FakeAiService : SkillProof.Application.Abstractions.IAiService
{
    public bool IsConfigured { get; set; } = true;
    public Func<SkillProof.Application.Abstractions.AiPrompt, string> Responder { get; set; } = _ => "{}";
    public List<SkillProof.Application.Abstractions.AiPrompt> Prompts { get; } = [];

    public Task<string> CompleteAsync(SkillProof.Application.Abstractions.AiPrompt prompt, CancellationToken ct)
    {
        if (!IsConfigured) throw new SkillProof.Application.Common.Exceptions.AiUnavailableException();
        lock (Prompts) Prompts.Add(prompt);
        return Task.FromResult(Responder(prompt));
    }
}

public sealed class StrictRateLimitFactory : ApiFactory
{
    protected override Dictionary<string, string> Settings() => new()
    {
        ["RateLimiting:AuthPerMinute"] = "3",
        ["RateLimiting:GlobalPerMinute"] = "100000",
        ["RateLimiting:UploadPerMinute"] = "100000",
        ["RateLimiting:AiPerMinute"] = "2"
    };
}
