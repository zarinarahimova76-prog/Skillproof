using FluentValidation;
using SkillProof.Application.Common.Validation;

namespace SkillProof.Application.Features.Profiles;

public sealed class UpdateCandidateProfileRequestValidator : AbstractValidator<UpdateCandidateProfileRequest>
{
    public UpdateCandidateProfileRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Headline).MaximumLength(200);
        RuleFor(x => x.Summary).MaximumLength(4000);
        RuleFor(x => x.Country).MaximumLength(100);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.EducationLevel).IsInEnum();
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 60);
        RuleFor(x => x.ExpectedSalary).GreaterThanOrEqualTo(0).When(x => x.ExpectedSalary.HasValue);
        RuleFor(x => x.SalaryCurrency).OptionalCurrency();
        RuleFor(x => x.Phone).MaximumLength(30).Matches(@"^[0-9+()\-\s]*$").When(x => !string.IsNullOrEmpty(x.Phone));
        RuleFor(x => x.GitHubUrl).OptionalHttpUrl();
        RuleFor(x => x.LinkedInUrl).OptionalHttpUrl();
    }
}

public sealed class UpdateVisibilityRequestValidator : AbstractValidator<UpdateVisibilityRequest>
{
    public UpdateVisibilityRequestValidator() => RuleFor(x => x.Visibility).IsInEnum();
}

public sealed class ExperienceRequestValidator : AbstractValidator<ExperienceRequest>
{
    public ExperienceRequestValidator()
    {
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Position).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).When(x => x.EndDate.HasValue)
            .WithMessage("End date must not be earlier than start date.");
    }
}

public sealed class EducationRequestValidator : AbstractValidator<EducationRequest>
{
    public EducationRequestValidator()
    {
        RuleFor(x => x.Institution).NotEmpty().MaximumLength(200);
        RuleFor(x => x.FieldOfStudy).MaximumLength(200);
        RuleFor(x => x.Level).IsInEnum();
        RuleFor(x => x.StartYear).InclusiveBetween(1950, 2100);
        RuleFor(x => x.EndYear).GreaterThanOrEqualTo(x => x.StartYear).When(x => x.EndYear.HasValue)
            .WithMessage("End year must not be earlier than start year.");
    }
}

public sealed class AddCandidateSkillRequestValidator : AbstractValidator<AddCandidateSkillRequest>
{
    public AddCandidateSkillRequestValidator()
    {
        RuleFor(x => x.SkillId).NotEmpty();
        RuleFor(x => x.DeclaredLevel).IsInEnum().When(x => x.DeclaredLevel.HasValue);
        RuleFor(x => x.YearsOfExperience).InclusiveBetween(0, 60).When(x => x.YearsOfExperience.HasValue);
    }
}

public sealed class UpdateCandidateSkillRequestValidator : AbstractValidator<UpdateCandidateSkillRequest>
{
    public UpdateCandidateSkillRequestValidator()
    {
        RuleFor(x => x.DeclaredLevel).IsInEnum().When(x => x.DeclaredLevel.HasValue);
        RuleFor(x => x.YearsOfExperience).InclusiveBetween(0, 60).When(x => x.YearsOfExperience.HasValue);
    }
}

public sealed class UpdateEmployerProfileRequestValidator : AbstractValidator<UpdateEmployerProfileRequest>
{
    public UpdateEmployerProfileRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PositionTitle).MaximumLength(150);
        RuleFor(x => x.Phone).MaximumLength(30).Matches(@"^[0-9+()\-\s]*$").When(x => !string.IsNullOrEmpty(x.Phone));
    }
}
