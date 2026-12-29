using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Infrastructure.Services;

namespace SkillProof.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>Применяет миграции, создаёт системные роли и (опционально) первого администратора из конфигурации.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        var db = sp.GetRequiredService<AppDbContext>();
        var mode = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.Initialization;

        switch (mode.ToLowerInvariant())
        {
            case "migrate":
                logger.LogInformation("Applying database migrations...");
                await db.Database.MigrateAsync(ct);
                break;
            case "ensurecreated":
                await db.Database.EnsureCreatedAsync(ct);
                break;
        }

        // Системные роли. Кроме них сеется только стартовый каталог заданий (StarterCatalog).
        var roleManager = sp.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new ApplicationRole(role));

        await BootstrapAdminAsync(sp, logger);

        if (sp.GetRequiredService<IOptions<BootstrapOptions>>().Value.StarterTasks)
            await StarterCatalog.AddAsync(db, sp.GetRequiredService<UserManager<ApplicationUser>>(), logger, ct);
    }

    private static async Task BootstrapAdminAsync(IServiceProvider sp, ILogger logger)
    {
        var options = sp.GetRequiredService<IOptions<BootstrapOptions>>().Value;
        if (string.IsNullOrWhiteSpace(options.AdminEmail) || string.IsNullOrWhiteSpace(options.AdminPassword)) return;

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByEmailAsync(options.AdminEmail) is not null) return;

        var admin = new ApplicationUser
        {
            Email = options.AdminEmail, UserName = options.AdminEmail, FirstName = "System", LastName = "Administrator", EmailConfirmed = true
        };
        var created = await userManager.CreateAsync(admin, options.AdminPassword);
        if (!created.Succeeded)
        {
            logger.LogError("Bootstrap admin was not created: {Errors}", string.Join("; ", created.Errors.Select(e => e.Description)));
            return;
        }
        await userManager.AddToRoleAsync(admin, Roles.Admin);
        logger.LogInformation("Bootstrap administrator {Email} created.", options.AdminEmail);
    }
}
