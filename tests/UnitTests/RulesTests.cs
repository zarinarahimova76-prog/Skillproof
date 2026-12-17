using SkillProof.Application.Features.Assignments;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;
using SkillProof.Domain.Rules;

namespace SkillProof.UnitTests;

public class ApplicationStatusRulesTests
{
    [Theory]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Reviewing, true)]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Rejected, true)]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Interview, false)]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Accepted, false)]
    [InlineData(ApplicationStatus.Reviewing, ApplicationStatus.Interview, true)]
    [InlineData(ApplicationStatus.Shortlisted, ApplicationStatus.Accepted, true)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Accepted, true)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Shortlisted, false)]
    [InlineData(ApplicationStatus.Accepted, ApplicationStatus.Rejected, false)]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Reviewing, false)]
    [InlineData(ApplicationStatus.Withdrawn, ApplicationStatus.Reviewing, false)]
    [InlineData(ApplicationStatus.Pending, ApplicationStatus.Withdrawn, false)]
    public void EmployerTransitions(ApplicationStatus from, ApplicationStatus to, bool allowed) =>
        Assert.Equal(allowed, ApplicationStatusRules.CanEmployerMove(from, to));

    [Theory]
    [InlineData(ApplicationStatus.Pending, true)]
    [InlineData(ApplicationStatus.Reviewing, true)]
    [InlineData(ApplicationStatus.Shortlisted, true)]
    [InlineData(ApplicationStatus.Interview, true)]
    [InlineData(ApplicationStatus.Accepted, false)]
    [InlineData(ApplicationStatus.Rejected, false)]
    [InlineData(ApplicationStatus.Withdrawn, false)]
    public void CandidateWithdraw(ApplicationStatus status, bool allowed) =>
        Assert.Equal(allowed, ApplicationStatusRules.CanCandidateWithdraw(status));

    [Fact]
    public void FinalStatuses()
    {
        Assert.True(ApplicationStatusRules.IsFinal(ApplicationStatus.Accepted));
        Assert.False(ApplicationStatusRules.IsFinal(ApplicationStatus.Interview));
    }
}

public class AssignmentRulesTests
{
    private static readonly DateTime Now = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(AssignmentStatus.Assigned)]
    [InlineData(AssignmentStatus.InProgress)]
    [InlineData(AssignmentStatus.RevisionRequested)]
    public void OverdueWorkableAssignmentExpires(AssignmentStatus status)
    {
        var a = new TaskAssignment { Status = status, DueAt = Now.AddMinutes(-1) };
        Assert.True(AssignmentRules.ExpireIfOverdue(a, Now));
        Assert.Equal(AssignmentStatus.Expired, a.Status);
    }

    [Theory]
    [InlineData(AssignmentStatus.Submitted)]
    [InlineData(AssignmentStatus.UnderReview)]
    [InlineData(AssignmentStatus.Completed)]
    [InlineData(AssignmentStatus.Cancelled)]
    public void NonWorkableAssignmentNeverExpires(AssignmentStatus status)
    {
        var a = new TaskAssignment { Status = status, DueAt = Now.AddDays(-30) };
        Assert.False(AssignmentRules.ExpireIfOverdue(a, Now));
        Assert.Equal(status, a.Status);
    }

    [Fact]
    public void AssignmentBeforeDeadlineStaysActive()
    {
        var a = new TaskAssignment { Status = AssignmentStatus.InProgress, DueAt = Now.AddHours(1) };
        Assert.False(AssignmentRules.ExpireIfOverdue(a, Now));
    }
}
