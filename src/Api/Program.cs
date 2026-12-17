using Serilog;
using SkillProof.Api.Infrastructure;
using SkillProof.Application;
using SkillProof.Infrastructure;
using SkillProof.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, services, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(), preserveStaticLogger: true);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddApiServices(builder.Configuration);

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging();

if (!app.Environment.IsDevelopment() && app.Configuration.GetValue("Https:Redirect", false))
    app.UseHttpsRedirection();

if (app.Configuration.GetValue("Swagger:Enabled", app.Environment.IsDevelopment()))
{
    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        foreach (var d in app.DescribeApiVersions())
            o.SwaggerEndpoint($"/swagger/{d.GroupName}/swagger.json", $"SkillProof API {d.GroupName}");
    });
}

app.UseCors(ServiceCollectionExtensions.CorsPolicy);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") }).AllowAnonymous();

app.Run();

/// <summary>Нужен для WebApplicationFactory в интеграционных тестах.</summary>
public partial class Program;
