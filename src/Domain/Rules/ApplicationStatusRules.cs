using SkillProof.Domain.Enums;

namespace SkillProof.Domain.Rules;

/// <summary>Правила переходов статусов отклика на вакансию.</summary>
public static class ApplicationStatusRules
{
    private static readonly Dictionary<ApplicationStatus, ApplicationStatus[]> EmployerTransitions = new()
    {
        [ApplicationStatus.Pending] = [ApplicationStatus.Reviewing, ApplicationStatus.Shortlisted, ApplicationStatus.Rejected],
        [ApplicationStatus.Reviewing] = [ApplicationStatus.Shortlisted, ApplicationStatus.Interview, ApplicationStatus.Rejected],
        [ApplicationStatus.Shortlisted] = [ApplicationStatus.Interview, ApplicationStatus.Accepted, ApplicationStatus.Rejected],
        [ApplicationStatus.Interview] = [ApplicationStatus.Accepted, ApplicationStatus.Rejected],
        [ApplicationStatus.Accepted] = [],
        [ApplicationStatus.Rejected] = [],
        [ApplicationStatus.Withdrawn] = []
    };

    public static bool CanEmployerMove(ApplicationStatus from, ApplicationStatus to) =>
        EmployerTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

    /// <summary>Кандидат может отозвать отклик, пока по нему не принято финальное решение.</summary>
    public static bool CanCandidateWithdraw(ApplicationStatus status) =>
        status is ApplicationStatus.Pending or ApplicationStatus.Reviewing
            or ApplicationStatus.Shortlisted or ApplicationStatus.Interview;

    public static bool IsFinal(ApplicationStatus status) =>
        status is ApplicationStatus.Accepted or ApplicationStatus.Rejected or ApplicationStatus.Withdrawn;
}
