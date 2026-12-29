using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Tasks;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Assignments;

public sealed record AssignmentDto(
    Guid Id, Guid TaskId, string TaskTitle, TaskDifficulty Difficulty, AssignmentStatus Status,
    Guid CandidateProfileId, string CandidateName,
    DateTime AssignedAt, DateTime DueAt, DateTime? CompletedAt, int SubmissionsCount, double? FinalPercent,
    IReadOnlyList<LocalizedTitleDto> TaskTitles);

public sealed record AssignmentSearchQuery : PagedQuery
{
    public AssignmentStatus? Status { get; init; }
    public Guid? TaskId { get; init; }
}

public interface IAssignmentService
{
    Task<AssignmentDto> TakeTaskAsync(Guid taskId, CancellationToken ct);
    Task<PagedResult<AssignmentDto>> GetMineAsync(AssignmentSearchQuery query, CancellationToken ct);
    Task<AssignmentDto> GetAsync(Guid id, CancellationToken ct);
    Task<AssignmentDto> CancelAsync(Guid id, CancellationToken ct);
    Task<AssignmentDto> RestartAsync(Guid id, CancellationToken ct);
}

internal static class AssignmentRules
{
    public const int MaxActiveAssignments = 5;

    public static bool IsWorkable(AssignmentStatus s) =>
        s is AssignmentStatus.Assigned or AssignmentStatus.InProgress or AssignmentStatus.RevisionRequested;

    /// <summary>Просроченное незавершённое задание переходит в Expired (ленивая проверка при обращении).</summary>
    public static bool ExpireIfOverdue(TaskAssignment a, DateTime now)
    {
        if (IsWorkable(a.Status) && a.DueAt < now)
        {
            a.Status = AssignmentStatus.Expired;
            return true;
        }
        return false;
    }
}
