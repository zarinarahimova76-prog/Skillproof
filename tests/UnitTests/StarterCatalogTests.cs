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

    [Theory]
    [InlineData("tg")]
    [InlineData("en")]
    public void EveryTaskIsTranslated(string language)
    {
        var translations = StarterCatalog.LoadTranslations(language);
        var items = StarterCatalog.Batches.SelectMany(b => b.Items).ToList();
        Assert.Equal(items.Select(i => i.Title).Order(), translations.Keys.Order());
        foreach (var i in items)
        {
            var t = translations[i.Title];
            Assert.InRange(t.Title.Length, 5, 200);
            Assert.Equal(i.Criteria.Length, t.Criteria.Count);
            Assert.All(t.Criteria, c => Assert.False(string.IsNullOrWhiteSpace(c.Name) || string.IsNullOrWhiteSpace(c.Description)));
            // Столько же пунктов и строк, как в русском тексте: ничего не потеряно при переводе.
            Assert.Equal(i.Description.Split('\n').Length, t.Description.Split('\n').Length);
            Assert.Equal(i.Instructions.Split('\n').Length, t.Instructions!.Split('\n').Length);
        }
    }

    [Fact]
    public void ExternalVacanciesLinkToTheirSource()
    {
        var items = StarterCatalog.ExternalVacancies;
        Assert.Equal(items.Length, items.Select(v => v.Url).Distinct().Count());
        foreach (var v in items)
        {
            Assert.StartsWith("https://somon.tj/adv/", v.Url);
            Assert.All(v.Skills, s => Assert.True(StarterCatalog.SkillCategories.ContainsKey(s), s));
            Assert.Contains(StarterCatalog.Batches.SelectMany(b => b.Items), i => i.Profession == v.Profession);
            Assert.DoesNotContain("+992", v.Description + v.Requirements);
            Assert.DoesNotContain("@", v.Description + v.Requirements);
        }
    }
}
