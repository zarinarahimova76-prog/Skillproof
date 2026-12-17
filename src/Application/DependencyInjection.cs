using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SkillProof.Application.Common;
using SkillProof.Application.Common.Services;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Features.Applications;
using SkillProof.Application.Features.Assessments;
using SkillProof.Application.Features.Assignments;
using SkillProof.Application.Features.Auth;
using SkillProof.Application.Features.Catalog;
using SkillProof.Application.Features.Companies;
using SkillProof.Application.Features.Favorites;
using SkillProof.Application.Features.Notifications;
using SkillProof.Application.Features.Profiles;
using SkillProof.Application.Features.Search;
using SkillProof.Application.Features.Submissions;
using SkillProof.Application.Features.Tasks;
using SkillProof.Application.Features.Users;
using SkillProof.Application.Features.Vacancies;

namespace SkillProof.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<INotifier, Notifier>();
        services.AddScoped<ICurrentProfiles, CurrentProfiles>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<ICandidateProfileService, CandidateProfileService>();
        services.AddScoped<IEmployerProfileService, EmployerProfileService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<ISkillCatalogService, SkillCatalogService>();
        services.AddScoped<IProfessionService, ProfessionService>();
        services.AddScoped<IPracticalTaskService, PracticalTaskService>();
        services.AddScoped<IAssignmentService, AssignmentService>();
        services.AddScoped<ISubmissionService, SubmissionService>();
        services.AddScoped<IAssessmentService, AssessmentService>();
        services.AddScoped<ICandidateViewService, CandidateViewService>();
        services.AddScoped<ICandidateSearchService, CandidateSearchService>();
        services.AddScoped<IFavoriteService, FavoriteService>();
        services.AddScoped<IVacancyService, VacancyService>();
        services.AddScoped<IJobApplicationService, JobApplicationService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<SkillProof.Application.Features.Ai.IAiAssistantService, SkillProof.Application.Features.Ai.AiAssistantService>();
        return services;
    }
}
