using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Infrastructure.Persistence;
using SkillProof.Infrastructure.Services;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SkillProof.Api.Infrastructure;

public static class ServiceCollectionExtensions
{
    public const string AuthPolicy = "auth";
    public const string UploadPolicy = "upload";
    public const string AiPolicy = "ai";
    public const string CorsPolicy = "frontend";

    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration config)
    {
        services.AddControllers(o => o.Filters.Add<FluentValidationFilter>())
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
            })
            .ConfigureApiBehaviorOptions(o =>
            {
                // Ошибки привязки модели (битый JSON, неверный enum) — в едином формате.
                o.InvalidModelStateResponseFactory = ctx =>
                {
                    var errors = ctx.ModelState.Where(e => e.Value?.Errors.Count > 0)
                        .ToDictionary(
                            e => string.IsNullOrEmpty(e.Key) ? "request" : JsonNamingPolicy.CamelCase.ConvertName(e.Key.TrimStart('$', '.')),
                            e => e.Value!.Errors.Select(x => string.IsNullOrEmpty(x.ErrorMessage) ? "Invalid value." : x.ErrorMessage).ToArray());
                    throw new ValidationFailedException(errors);
                };
            });

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddApiVersioning(o =>
            {
                o.DefaultApiVersion = new ApiVersion(1, 0);
                o.ReportApiVersions = true;
                o.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(o => { o.GroupNameFormat = "'v'VVV"; o.SubstituteApiVersionInUrl = true; });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(o =>
        {
            o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
                Description = "JWT access token: `Bearer {token}`"
            });
            o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", doc)] = []
            });
            o.CustomSchemaIds(SwaggerSchemaIds.For);
            o.OperationFilter<SuccessResponseTypeFilter>();
            o.SupportNonNullableReferenceTypes();
            o.SchemaFilter<NonNullableRequiredSchemaFilter>();
        });
        services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();

        AddAuth(services);
        AddRateLimiting(services, config);

        var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddPolicy(CorsPolicy, p =>
        {
            if (origins.Length > 0)
                p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }));

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);
        return services;
    }

    private static void AddAuth(IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((o, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                o.MapInboundClaims = false;
                o.RequireHttpsMetadata = false; // TLS завершается на reverse proxy
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true, ValidIssuer = jwt.Issuer,
                    ValidateAudience = true, ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
            });

        // Все endpoints защищены по умолчанию; открытые помечаются [AllowAnonymous].
        services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    private static void AddRateLimiting(IServiceCollection services, IConfiguration config)
    {
        var global = config.GetValue("RateLimiting:GlobalPerMinute", 300);
        var auth = config.GetValue("RateLimiting:AuthPerMinute", 10);
        var upload = config.GetValue("RateLimiting:UploadPerMinute", 20);
        var aiLimit = config.GetValue("RateLimiting:AiPerMinute", 10);
        var aiDaily = config.GetValue("RateLimiting:AiPerDay", 30);

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString();
                ctx.HttpContext.Response.ContentType = "application/problem+json";
                await ctx.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = 429, Title = "Too many requests", Detail = "Rate limit exceeded. Try again later.",
                    Extensions = { ["code"] = "rate_limited" }
                }, ct);
            };

            static string Key(HttpContext c) =>
                c.User.FindFirst("sub")?.Value ?? c.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c =>
                RateLimitPartition.GetFixedWindowLimiter("g:" + Key(c), _ => new FixedWindowRateLimiterOptions
                { PermitLimit = global, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            o.AddPolicy(AuthPolicy, c => RateLimitPartition.GetFixedWindowLimiter(
                "a:" + (c.Connection.RemoteIpAddress?.ToString() ?? "anonymous"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = auth, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            // Каждый AI-запрос платный, поэтому кроме минутного лимита есть дневной.
            o.AddPolicy(AiPolicy, c => RateLimitPartition.Get("ai:" + Key(c), _ => RateLimiter.CreateChained(
                new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = aiLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
                new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = aiDaily, Window = TimeSpan.FromDays(1), QueueLimit = 0 }))));

            o.AddPolicy(UploadPolicy, c => RateLimitPartition.GetFixedWindowLimiter(
                "u:" + Key(c),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = upload, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
    }
}

internal sealed class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider) : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        foreach (var d in provider.ApiVersionDescriptions)
            options.SwaggerDoc(d.GroupName, new OpenApiInfo
            {
                Title = "SkillProof API",
                Version = d.ApiVersion.ToString(),
                Description = "Backend платформы подтверждения профессиональных навыков и поиска работы."
            });
    }
}
