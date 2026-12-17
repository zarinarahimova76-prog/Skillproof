using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Scoring;

/// <summary>Оценка по одному критерию (входные данные расчёта).</summary>
public sealed record CriterionResult(Guid CriterionId, Guid? SkillId, int MaxScore, double Score);

/// <summary>Результат расчёта по одной проверке.</summary>
public sealed record AssessmentCalculation(
    double TotalScore,
    double MaxScore,
    double Percent,
    IReadOnlyDictionary<Guid, double> SkillPercents);

/// <summary>Результат конкретной проверки по навыку (для агрегирования).</summary>
public sealed record SkillTaskResult(double Percent, TaskDifficulty Difficulty);

public sealed record SkillAggregate(double Score, int TasksCount, SkillLevel? Level);

/// <summary>
/// Прозрачный алгоритм оценивания (без побочных эффектов, полностью покрывается unit-тестами).
///
/// 1. Балл за задание = сумма баллов по критериям / сумма максимумов × 100.
/// 2. Балл по навыку в задании = то же, но только по критериям, привязанным к навыку.
///    Если к навыку не привязан ни один критерий — берётся балл за всё задание.
/// 3. Агрегат по навыку = среднее результатов всех завершённых проверок, взвешенное сложностью задания
///    (Easy=1, Medium=2, Hard=3, Expert=4).
/// 4. Навык подтверждается, если хотя бы одна проверка набрала не меньше <see cref="PassThreshold"/>.
///    Уровень определяется по баллу (50/70/85/95) и ограничен сложностью самого трудного
///    успешно выполненного задания.
/// </summary>
public static class ScoringPolicy
{
    public const double PassThreshold = 50;
    public const double IntermediateThreshold = 70;
    public const double AdvancedThreshold = 85;
    public const double ExpertThreshold = 95;

    public static AssessmentCalculation Calculate(IReadOnlyCollection<CriterionResult> results, IEnumerable<Guid> taskSkillIds)
    {
        if (results.Count == 0)
            throw new ArgumentException("At least one criterion result is required.", nameof(results));

        foreach (var r in results)
        {
            if (r.MaxScore <= 0) throw new ArgumentException("Criterion max score must be positive.", nameof(results));
            if (r.Score < 0 || r.Score > r.MaxScore)
                throw new ArgumentException("Criterion score must be between 0 and its max score.", nameof(results));
        }

        var total = results.Sum(r => r.Score);
        var max = results.Sum(r => (double)r.MaxScore);
        var percent = Percent(total, max);

        // Для каждого навыка задания: критерии, привязанные к навыку; если их нет — результат всего задания.
        var skillPercents = new Dictionary<Guid, double>();
        foreach (var skillId in taskSkillIds.Distinct())
        {
            var linked = results.Where(r => r.SkillId == skillId).ToList();
            skillPercents[skillId] = linked.Count > 0
                ? Percent(linked.Sum(x => x.Score), linked.Sum(x => (double)x.MaxScore))
                : percent;
        }

        return new AssessmentCalculation(Round(total), max, percent, skillPercents);
    }

    public static SkillAggregate Aggregate(IReadOnlyCollection<SkillTaskResult> results)
    {
        if (results.Count == 0) return new SkillAggregate(0, 0, null);

        var weightSum = results.Sum(r => (double)(int)r.Difficulty);
        var score = Round(results.Sum(r => r.Percent * (int)r.Difficulty) / weightSum);

        var passed = results.Where(r => r.Percent >= PassThreshold).ToList();
        if (passed.Count == 0) return new SkillAggregate(score, results.Count, null);

        var cap = (int)passed.Max(r => r.Difficulty);
        var byScore = score switch
        {
            >= ExpertThreshold => SkillLevel.Expert,
            >= AdvancedThreshold => SkillLevel.Advanced,
            >= IntermediateThreshold => SkillLevel.Intermediate,
            >= PassThreshold => SkillLevel.Beginner,
            // Средний балл ниже порога, но есть успешная проверка: подтверждаем начальный уровень.
            _ => SkillLevel.Beginner
        };
        var level = (SkillLevel)Math.Min((int)byScore, cap);
        return new SkillAggregate(score, results.Count, level);
    }

    /// <summary>Средний балл профиля по подтверждённым навыкам.</summary>
    public static double ProfileScore(IReadOnlyCollection<double> verifiedSkillScores) =>
        verifiedSkillScores.Count == 0 ? 0 : Round(verifiedSkillScores.Average());

    private static double Percent(double score, double max) => max <= 0 ? 0 : Round(score / max * 100);
    private static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
