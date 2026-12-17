using SkillProof.Domain.Enums;
using SkillProof.Domain.Scoring;

namespace SkillProof.UnitTests;

public class ScoringPolicyTests
{
    private static readonly Guid SkillA = Guid.NewGuid();
    private static readonly Guid SkillB = Guid.NewGuid();

    private static CriterionResult C(int max, double score, Guid? skill = null) => new(Guid.NewGuid(), skill, max, score);

    [Fact]
    public void Calculate_SumsCriteriaAndReturnsPercent()
    {
        var result = ScoringPolicy.Calculate([C(10, 8), C(20, 15), C(20, 20)], [SkillA]);

        Assert.Equal(43, result.TotalScore);
        Assert.Equal(50, result.MaxScore);
        Assert.Equal(86, result.Percent);
    }

    [Fact]
    public void Calculate_RoundsPercentToTwoDecimals()
    {
        var result = ScoringPolicy.Calculate([C(3, 1)], []);
        Assert.Equal(33.33, result.Percent);
    }

    [Fact]
    public void Calculate_SkillWithLinkedCriteria_UsesOnlyThoseCriteria()
    {
        var result = ScoringPolicy.Calculate(
            [C(10, 10, SkillA), C(10, 0, SkillB), C(10, 5, SkillB)], [SkillA, SkillB]);

        Assert.Equal(100, result.SkillPercents[SkillA]);
        Assert.Equal(25, result.SkillPercents[SkillB]); // (0 + 5) / (10 + 10)
        Assert.Equal(50, result.Percent);
    }

    [Fact]
    public void Calculate_SkillWithoutLinkedCriteria_FallsBackToTaskPercent()
    {
        var result = ScoringPolicy.Calculate([C(10, 6), C(10, 8)], [SkillA]);
        Assert.Equal(70, result.SkillPercents[SkillA]);
    }

    [Fact]
    public void Calculate_IgnoresDuplicateSkillIds()
    {
        var result = ScoringPolicy.Calculate([C(10, 5)], [SkillA, SkillA]);
        Assert.Single(result.SkillPercents);
    }

    [Theory]
    [InlineData(10, -1)]
    [InlineData(10, 10.01)]
    public void Calculate_RejectsScoreOutOfRange(int max, double score) =>
        Assert.Throws<ArgumentException>(() => ScoringPolicy.Calculate([C(max, score)], []));

    [Fact]
    public void Calculate_RejectsNonPositiveMaxAndEmptyInput()
    {
        Assert.Throws<ArgumentException>(() => ScoringPolicy.Calculate([C(0, 0)], []));
        Assert.Throws<ArgumentException>(() => ScoringPolicy.Calculate([], []));
    }

    [Fact]
    public void Aggregate_NoResults_IsNotVerified()
    {
        var a = ScoringPolicy.Aggregate([]);
        Assert.Null(a.Level);
        Assert.Equal(0, a.TasksCount);
    }

    [Fact]
    public void Aggregate_WeightsByDifficulty()
    {
        // Easy (вес 1): 100, Hard (вес 3): 60 => (100*1 + 60*3) / 4 = 70
        var a = ScoringPolicy.Aggregate([new(100, TaskDifficulty.Easy), new(60, TaskDifficulty.Hard)]);
        Assert.Equal(70, a.Score);
        Assert.Equal(2, a.TasksCount);
    }

    [Theory]
    [InlineData(49.99, null)]
    [InlineData(50, SkillLevel.Beginner)]
    [InlineData(69.99, SkillLevel.Beginner)]
    [InlineData(70, SkillLevel.Intermediate)]
    [InlineData(85, SkillLevel.Advanced)]
    [InlineData(95, SkillLevel.Expert)]
    [InlineData(100, SkillLevel.Expert)]
    public void Aggregate_LevelThresholds_ForExpertTask(double percent, SkillLevel? expected)
    {
        var a = ScoringPolicy.Aggregate([new(percent, TaskDifficulty.Expert)]);
        Assert.Equal(expected, a.Level);
    }

    [Theory]
    [InlineData(TaskDifficulty.Easy, SkillLevel.Beginner)]
    [InlineData(TaskDifficulty.Medium, SkillLevel.Intermediate)]
    [InlineData(TaskDifficulty.Hard, SkillLevel.Advanced)]
    [InlineData(TaskDifficulty.Expert, SkillLevel.Expert)]
    public void Aggregate_LevelIsCappedByTaskDifficulty(TaskDifficulty difficulty, SkillLevel expected)
    {
        var a = ScoringPolicy.Aggregate([new(100, difficulty)]);
        Assert.Equal(expected, a.Level);
    }

    [Fact]
    public void Aggregate_FailedTaskDoesNotRaiseCapButStillCounts()
    {
        // Успешная лёгкая задача + проваленная сложная: уровень ограничен Easy => Beginner.
        var a = ScoringPolicy.Aggregate([new(100, TaskDifficulty.Easy), new(10, TaskDifficulty.Expert)]);
        Assert.Equal(SkillLevel.Beginner, a.Level);
        Assert.Equal(2, a.TasksCount);
    }

    [Fact]
    public void Aggregate_OnlyFailedResults_IsNotVerified()
    {
        var a = ScoringPolicy.Aggregate([new(30, TaskDifficulty.Medium), new(45, TaskDifficulty.Hard)]);
        Assert.Null(a.Level);
    }

    [Fact]
    public void ProfileScore_IsAverageOfVerifiedSkills()
    {
        Assert.Equal(0, ScoringPolicy.ProfileScore([]));
        Assert.Equal(80, ScoringPolicy.ProfileScore([70, 90]));
    }
}
