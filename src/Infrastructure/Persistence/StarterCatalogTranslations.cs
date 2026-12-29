using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SkillProof.Domain.Entities;

namespace SkillProof.Infrastructure.Persistence;

internal static partial class StarterCatalog
{
    internal static readonly string[] Languages = ["tg", "en"];

    /// <summary>
    /// Переводы лежат в текстовых файлах TaskTranslations/tg.txt и en.txt, чтобы их мог вычитать человек без знания C#.
    /// Формат: «### русское название», затем название, описание, инструкции и критерии («Название | пояснение»), разделённые строкой «---».
    /// </summary>
    internal static Dictionary<string, TaskTranslation> LoadTranslations(string language)
    {
        using var stream = typeof(StarterCatalog).Assembly.GetManifestResourceStream($"TaskTranslations.{language}")
                           ?? throw new InvalidOperationException($"No task translations for '{language}'.");
        using var reader = new StreamReader(stream);
        var text = "\n" + reader.ReadToEnd().ReplaceLineEndings("\n");
        var result = new Dictionary<string, TaskTranslation>();
        foreach (var block in text.Split("\n### ").Skip(1))
        {
            var end = block.IndexOf('\n');
            var parts = block[(end + 1)..].Split("\n---\n");
            if (parts.Length != 4) throw new InvalidOperationException($"Bad translation block '{block[..end]}' ({language}).");
            result.Add(block[..end].Trim(), new TaskTranslation
            {
                Language = language, Title = parts[0].Trim(), Description = parts[1].Trim(), Instructions = parts[2].Trim(),
                Criteria = parts[3].Trim().Split('\n').Select(l => l.Split(" | ", 2)).Select(p => new CriterionText(p[0].Trim(), p[1].Trim())).ToList()
            });
        }
        return result;
    }

    /// <summary>
    /// Приводит переводы стартовых заданий к файлам: исправления в файлах доходят до сайта при следующем запуске.
    /// Задания, текст которых администратор изменил, не трогаются: перевод к ним уже не подходит.
    /// </summary>
    private static async Task SyncTranslationsAsync(AppDbContext db, ILogger logger, CancellationToken ct)
    {
        var items = Batches.SelectMany(b => b.Items).ToDictionary(i => i.Title);
        var titles = items.Keys.ToList();
        var tasks = await db.PracticalTasks.Include(t => t.Translations).Include(t => t.Criteria)
            .Where(t => t.Author.Email == AuthorEmail && titles.Contains(t.Title)).ToListAsync(ct);
        var changed = 0;
        foreach (var language in Languages)
        {
            var translations = LoadTranslations(language);
            foreach (var task in tasks)
            {
                var item = items[task.Title];
                if (task.Description != item.Description || task.Instructions != item.Instructions
                    || !task.Criteria.OrderBy(c => c.Order).Select(c => c.Name).SequenceEqual(item.Criteria.Select(c => c.Name))
                    || !translations.TryGetValue(task.Title, out var source)) continue;

                var target = task.Translations.FirstOrDefault(x => x.Language == language);
                if (target is null) task.Translations.Add(target = new TaskTranslation { Language = language });
                else if (target.Title == source.Title && target.Description == source.Description
                         && target.Instructions == source.Instructions && target.Criteria.SequenceEqual(source.Criteria)) continue;
                (target.Title, target.Description, target.Instructions, target.Criteria) =
                    (source.Title, source.Description, source.Instructions, source.Criteria);
                changed++;
            }
        }
        if (changed == 0) return;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Starter catalog: {Count} task translations updated.", changed);
    }
}
