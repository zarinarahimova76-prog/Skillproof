using SkillProof.Infrastructure.Persistence;

namespace SkillProof.UnitTests;

public class StarterCatalogTests
{
    [Fact]
    public void ItemsAreCompleteAndFitTheDatabaseLimits()
    {
        Assert.Equal(12, StarterCatalog.Items.Length);
        Assert.Equal(StarterCatalog.Items.Length, StarterCatalog.Items.Select(i => i.Title).Distinct().Count());
        foreach (var i in StarterCatalog.Items)
        {
            Assert.InRange(i.Title.Length, 5, 200);
            // Условие вместе с решением должно помещаться в бесплатный лимит ИИ.
            Assert.InRange(i.Description.Length + i.Instructions.Length + i.Criteria.Sum(c => c.Description.Length), 200, 3000);
            Assert.Equal(100, i.Criteria.Sum(c => c.Max));
            Assert.All(i.Criteria, c => Assert.True(StarterCatalog.SkillCategories.ContainsKey(c.Skill), c.Skill));
        }
    }
}
