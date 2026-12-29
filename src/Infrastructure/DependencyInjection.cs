using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkillProof.Application.Abstractions;
using SkillProof.Domain.Entities;
using SkillProof.Infrastructure.Persistence;
using SkillProof.Infrastructure.Services;

namespace SkillProof.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
            npgsql.EnableRetryOnFailure(3);
        }));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<ITransactionRunner, TransactionRunner>();

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = false;
                o.User.RequireUniqueEmail = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddOptions<JwtOptions>().Bind(config.GetSection(JwtOptions.Section)).ValidateDataAnnotations().ValidateOnStart();
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        services.Configure<BrevoOptions>(config.GetSection(BrevoOptions.Section));
        services.Configure<EmailOptions>(config.GetSection(EmailOptions.Section));
        services.Configure<FileStorageOptions>(config.GetSection(FileStorageOptions.Section));
        services.Configure<DatabaseOptions>(config.GetSection(DatabaseOptions.Section));
        services.Configure<BootstrapOptions>(config.GetSection(BootstrapOptions.Section));
        services.Configure<AuthOptions>(config.GetSection(AuthOptions.Section));

        // Ключ Groq (бесплатный тариф) главнее ключа Claude.
        services.AddOptions<AnthropicOptions>().Bind(config.GetSection(AnthropicOptions.Section));
        services.AddOptions<GroqOptions>().Bind(config.GetSection(GroqOptions.Section));
        var anthropic = config.GetSection(AnthropicOptions.Section).Get<AnthropicOptions>() ?? new AnthropicOptions();
        var groq = config.GetSection(GroqOptions.Section).Get<GroqOptions>() ?? new GroqOptions();
        if (groq.IsConfigured) services.AddHttpClient<IAiService, GroqAiService>(c => Configure(c, groq.BaseUrl, groq.TimeoutSeconds));
        else services.AddHttpClient<IAiService, AnthropicAiService>(c => Configure(c, anthropic.BaseUrl, anthropic.TimeoutSeconds));

        static void Configure(HttpClient c, string baseUrl, int timeoutSeconds)
        {
            c.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 300));
        }

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddHttpClient(GoogleTokenVerifier.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        var brevo = config.GetSection(BrevoOptions.Section).Get<BrevoOptions>() ?? new BrevoOptions();
        if (brevo.IsConfigured)
            services.AddHttpClient<IEmailSender, BrevoEmailSender>(c =>
            {
                c.BaseAddress = new Uri(brevo.BaseUrl.TrimEnd('/') + "/");
                c.Timeout = TimeSpan.FromSeconds(15);
            });
        else if (!string.IsNullOrWhiteSpace(config[$"{SmtpOptions.Section}:Host"]))
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LoggingEmailSender>();

        return services;
    }
}
