using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkillProof.Domain.Enums;
using SkillProof.Infrastructure.Persistence;
using SkillProof.IntegrationTests.Infrastructure;

namespace SkillProof.IntegrationTests;

public class StarterCatalogFactory : ApiFactory
{
    protected override Dictionary<string, string> Settings() => new(base.Settings()) { ["Bootstrap:StarterTasks"] = "true" };
}

public class StarterCatalogTests(StarterCatalogFactory factory) : IClassFixture<StarterCatalogFactory>
{
    [Fact]
    public async Task CandidateSeesStarterTasksAndRestartDoesNotAddThemAgain()
    {
        var candidate = await new Scenario(factory).RegisterCandidateAsync();
        var page = await candidate.Client.GetFromJsonAsync<JsonElement>("/api/v1/tasks?pageSize=50");
        Assert.Equal(39, page.GetProperty("totalCount").GetInt32());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var task = await db.PracticalTasks.FirstAsync();
            task.Title = "Переименовано администратором";
            task.Status = PracticalTaskStatus.Archived;
            await db.SaveChangesAsync();
        }
        await factory.Services.InitializeDatabaseAsync();

        page = await candidate.Client.GetFromJsonAsync<JsonElement>("/api/v1/tasks?pageSize=50");
        Assert.Equal(38, page.GetProperty("totalCount").GetInt32());
    }
}
