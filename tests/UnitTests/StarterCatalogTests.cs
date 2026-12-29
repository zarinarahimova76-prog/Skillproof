using SkillProof.Domain.Enums;
using SkillProof.Infrastructure.Persistence;

namespace SkillProof.UnitTests;

public class StarterCatalogTests
{
    [Fact]
    public void ItemsAreCompleteAndFitTheDatabaseLimits()
    {
        var items = StarterCatalog.Batches.SelectMany(b => b.Items).ToList();
        Assert.Equal(39, items.Count);
        Assert.Equal(items.Count, items.Select(i => i.Title).Distinct().Count());
        foreach (var i in items)
        {
            Assert.InRange(i.Title.Length, 5, 200);
            // Условие вместе с решением должно помещаться в бесплатный лимит ИИ.
            Assert.InRange(i.Description.Length + i.Instructions.Length + i.Criteria.Sum(c => c.Description.Length), 200, 3000);
            Assert.Equal(100, i.Criteria.Sum(c => c.Max));
            Assert.All(i.Criteria, c => Assert.True(StarterCatalog.SkillCategories.ContainsKey(c.Skill), c.Skill));
        }
    }

    [Fact]
    public void EverySkillHasEasyMediumAndHardTasks()
    {
        var items = StarterCatalog.Batches.SelectMany(b => b.Items).ToList();
        // Главный навык задания: тот, которому посвящён первый критерий.
        foreach (var skill in StarterCatalog.SkillCategories.Keys)
            foreach (var level in new[] { TaskDifficulty.Easy, TaskDifficulty.Medium, TaskDifficulty.Hard })
                Assert.True(items.Any(i => i.Criteria[0].Skill == skill && i.Difficulty == level), $"{skill}: {level}");
    }
}
