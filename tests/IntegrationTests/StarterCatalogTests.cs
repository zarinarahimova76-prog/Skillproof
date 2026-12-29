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
            var task = await db.PracticalTasks.FirstAsync(t => t.Title == "Калькулятор скидок на Python");
            task.Title = "Переименовано администратором";
            task.Status = PracticalTaskStatus.Archived;
            await db.SaveChangesAsync();
        }
        await factory.Services.InitializeDatabaseAsync();

        page = await candidate.Client.GetFromJsonAsync<JsonElement>("/api/v1/tasks?pageSize=50");
        Assert.Equal(38, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task TasksAreTranslatedAndEditingTheTextRemovesTheOldTranslation()
    {
        var candidate = await new Scenario(factory).RegisterCandidateAsync();
        var found = await candidate.Client.GetFromJsonAsync<JsonElement>("/api/v1/tasks?search=Test%20cases%20for%20a%20sign-in");
        var item = Assert.Single(found.GetProperty("items").EnumerateArray());
        Assert.Equal(2, item.GetProperty("titles").GetArrayLength());
        var id = item.GetProperty("id").GetGuid();

        var task = await candidate.Client.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{id}");
        foreach (var t in task.GetProperty("translations").EnumerateArray())
            Assert.Equal(task.GetProperty("criteria").GetArrayLength(), t.GetProperty("criteria").GetArrayLength());

        var admin = await new Scenario(factory).AdminAsync();
        var edit = await admin.Client.PatchAsJsonAsync($"/api/v1/tasks/{id}/content", new
        {
            title = task.GetProperty("title").GetString(), description = "Новое условие задания", instructions = (string?)null
        });
        edit.EnsureSuccessStatusCode();
        await factory.Services.InitializeDatabaseAsync(); // перезапуск не возвращает устаревший перевод
        task = await candidate.Client.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{id}");
        Assert.Equal(0, task.GetProperty("translations").GetArrayLength());
    }

    [Fact]
    public async Task ExternalVacanciesShowTheSourceAndRejectApplications()
    {
        var candidate = await new Scenario(factory).RegisterCandidateAsync();
        var page = await candidate.Client.GetFromJsonAsync<JsonElement>("/api/v1/vacancies?pageSize=50&search=Fintech");
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        var item = page.GetProperty("items")[0];
        Assert.Equal("Fintech Stan", item.GetProperty("companyName").GetString());
        Assert.Equal("Somon.tj", item.GetProperty("sourceName").GetString());

        var id = item.GetProperty("id").GetGuid();
        var vacancy = await candidate.Client.GetFromJsonAsync<JsonElement>($"/api/v1/vacancies/{id}");
        Assert.StartsWith("https://somon.tj/", vacancy.GetProperty("sourceUrl").GetString());
        Assert.False(vacancy.GetProperty("companyVerified").GetBoolean());

        var apply = await candidate.Client.PostAsJsonAsync($"/api/v1/vacancies/{id}/applications", new { coverLetter = (string?)null });
        Assert.False(apply.IsSuccessStatusCode);
    }
}
