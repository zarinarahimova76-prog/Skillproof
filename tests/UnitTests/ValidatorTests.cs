using FluentValidation.TestHelper;
using SkillProof.Application.Features.Auth;
using SkillProof.Application.Features.Profiles;
using SkillProof.Application.Features.Submissions;
using SkillProof.Application.Features.Tasks;
using SkillProof.Application.Features.Vacancies;
using SkillProof.Application.Features.Assessments;
using SkillProof.Domain.Enums;

namespace SkillProof.UnitTests;

public class ValidatorTests
{
    [Theory]
    [InlineData("short1A", false)]
    [InlineData("alllowercase1", false)]
    [InlineData("ALLUPPERCASE1", false)]
    [InlineData("NoDigitsHere", false)]
    [InlineData("Valid1Password", true)]
    public void RegisterPasswordPolicy(string password, bool valid)
    {
        var result = new RegisterRequestValidator().TestValidate(new RegisterRequest("a@b.com", password, "A", "B"));
        Assert.Equal(valid, result.IsValid);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public void RegisterRejectsInvalidEmail(string email) =>
        new RegisterRequestValidator().TestValidate(new RegisterRequest(email, "Valid1Password", "A", "B"))
            .ShouldHaveValidationErrorFor(x => x.Email);

    [Fact]
    public void ChangePasswordMustDiffer() =>
        new ChangePasswordRequestValidator().TestValidate(new ChangePasswordRequest("Same1Password", "Same1Password"))
            .ShouldHaveValidationErrorFor(x => x.NewPassword);

    [Theory]
    [InlineData("https://example.com/repo", true)]
    [InlineData("http://example.com", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("not a url", false)]
    public void SubmissionLinksMustBeHttp(string url, bool valid) =>
        Assert.Equal(valid, new AddLinkRequestValidator().TestValidate(new AddLinkRequest(url, null)).IsValid);

    [Fact]
    public void VacancySalaryRangeMustBeOrdered()
    {
        var v = new VacancyRequestValidator();
        var bad = new VacancyRequest { Title = "T", Description = "D", SalaryMin = 5000, SalaryMax = 1000, SalaryCurrency = "USD" };
        v.TestValidate(bad).ShouldHaveValidationErrorFor(x => x.SalaryMax);

        var ok = new VacancyRequest { Title = "T", Description = "D", SalaryMin = 1000, SalaryMax = 5000, SalaryCurrency = "USD" };
        Assert.True(v.TestValidate(ok).IsValid);
    }

    [Fact]
    public void VacancySalaryRequiresCurrency() =>
        new VacancyRequestValidator().TestValidate(new VacancyRequest { Title = "T", Description = "D", SalaryMin = 100 })
            .ShouldHaveValidationErrorFor(x => x.SalaryCurrency);

    [Fact]
    public void VacancyRejectsDuplicateSkills()
    {
        var id = Guid.NewGuid();
        var req = new VacancyRequest
        {
            Title = "T", Description = "D",
            Skills = [new VacancySkillRequest(id, true, null), new VacancySkillRequest(id, false, null)]
        };
        new VacancyRequestValidator().TestValidate(req).ShouldHaveValidationErrorFor(x => x.Skills);
    }

    [Fact]
    public void ExperienceEndDateCannotPrecedeStart() =>
        new ExperienceRequestValidator().TestValidate(
                new ExperienceRequest("C", "P", new DateOnly(2024, 5, 1), new DateOnly(2024, 1, 1), null))
            .ShouldHaveValidationErrorFor(x => x.EndDate);

    [Fact]
    public void EducationEndYearCannotPrecedeStart() =>
        new EducationRequestValidator().TestValidate(new EducationRequest("U", EducationLevel.Bachelor, null, 2022, 2020))
            .ShouldHaveValidationErrorFor(x => x.EndYear);

    [Fact]
    public void TaskCriterionScoreBounds()
    {
        var v = new CriterionRequestValidator();
        v.TestValidate(new CriterionRequest("A", null, 0, null)).ShouldHaveValidationErrorFor(x => x.MaxScore);
        v.TestValidate(new CriterionRequest("A", null, 101, null)).ShouldHaveValidationErrorFor(x => x.MaxScore);
        Assert.True(v.TestValidate(new CriterionRequest("A", null, 10, null)).IsValid);
    }

    [Fact]
    public void TaskRejectsMoreThan20Criteria()
    {
        var criteria = Enumerable.Range(0, 21).Select(i => new CriterionRequest($"C{i}", null, 5, null)).ToList();
        new PracticalTaskRequestValidator().TestValidate(
                new PracticalTaskRequest("T", "D", null, TaskDifficulty.Easy, null, 7, [], criteria))
            .ShouldHaveValidationErrorFor(x => x.Criteria);
    }

    [Fact]
    public void ScoresRejectNegativeAndDuplicateCriteria()
    {
        var id = Guid.NewGuid();
        var v = new SaveScoresRequestValidator();
        Assert.False(v.TestValidate(new SaveScoresRequest(null, [new ScoreInput(id, -1, null)])).IsValid);
        Assert.False(v.TestValidate(new SaveScoresRequest(null, [new ScoreInput(id, 1, null), new ScoreInput(id, 2, null)])).IsValid);
        Assert.True(v.TestValidate(new SaveScoresRequest(null, [new ScoreInput(id, 1, null)])).IsValid);
    }

    [Fact]
    public void RevisionRequestNeedsComment() =>
        new RequestRevisionRequestValidator().TestValidate(new RequestRevisionRequest(""))
            .ShouldHaveValidationErrorFor(x => x.Comment);

    [Fact]
    public void ProfileUrlsMustBeHttp() =>
        new UpdateCandidateProfileRequestValidator().TestValidate(new UpdateCandidateProfileRequest(
                "A", "B", null, null, null, null, null, EducationLevel.None, 1, null, null, true, null, "javascript:alert(1)", null))
            .ShouldHaveValidationErrorFor(x => x.GitHubUrl);
}
