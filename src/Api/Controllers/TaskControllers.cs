using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SkillProof.Api.Infrastructure;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Assessments;
using SkillProof.Application.Features.Assignments;
using SkillProof.Application.Features.Submissions;
using SkillProof.Application.Features.Tasks;
using SkillProof.Domain.Common;

namespace SkillProof.Api.Controllers;

/// <summary>Практические задания: каталог, создание и публикация.</summary>
[Route($"{Base}/tasks")]
public sealed class TasksController(IPracticalTaskService tasks, IAssignmentService assignments) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TaskListItemDto>>> Search([FromQuery] TaskSearchQuery query, CancellationToken ct) =>
        await tasks.SearchAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PracticalTaskDto>> Get(Guid id, CancellationToken ct) => await tasks.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PracticalTaskDto>> Create(PracticalTaskRequest request, CancellationToken ct)
    {
        var task = await tasks.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    /// <summary>Полное редактирование (навыки, критерии, сложность) — только для черновика.</summary>
    [HttpPut("{id:guid}"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PracticalTaskDto>> Update(Guid id, PracticalTaskRequest request, CancellationToken ct) =>
        await tasks.UpdateAsync(id, request, ct);

    /// <summary>Правка текста (название, описание, инструкции) — для черновика и опубликованного задания.</summary>
    [HttpPatch("{id:guid}/content"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PracticalTaskDto>> UpdateContent(Guid id, UpdateTaskContentRequest request, CancellationToken ct) =>
        await tasks.UpdateContentAsync(id, request, ct);

    [HttpPost("{id:guid}/publish"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PracticalTaskDto>> Publish(Guid id, CancellationToken ct) => await tasks.PublishAsync(id, ct);

    [HttpPost("{id:guid}/archive"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PracticalTaskDto>> Archive(Guid id, CancellationToken ct) => await tasks.ArchiveAsync(id, ct);

    /// <summary>Кандидат получает задание (создаётся назначение со сроком выполнения).</summary>
    [HttpPost("{id:guid}/assignments"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<AssignmentDto>> Take(Guid id, CancellationToken ct) => Created201(await assignments.TakeTaskAsync(id, ct));
}

/// <summary>Назначения заданий и история отправок по ним.</summary>
[Route($"{Base}/assignments")]
public sealed class AssignmentsController(IAssignmentService assignments, ISubmissionService submissions) : ApiControllerBase
{
    [HttpGet("mine"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<PagedResult<AssignmentDto>>> Mine([FromQuery] AssignmentSearchQuery query, CancellationToken ct) =>
        await assignments.GetMineAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AssignmentDto>> Get(Guid id, CancellationToken ct) => await assignments.GetAsync(id, ct);

    [HttpPost("{id:guid}/cancel"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<AssignmentDto>> Cancel(Guid id, CancellationToken ct) => await assignments.CancelAsync(id, ct);

    [HttpPost("{id:guid}/restart"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<AssignmentDto>> Restart(Guid id, CancellationToken ct) => await assignments.RestartAsync(id, ct);

    /// <summary>История отправок (версий решения) по назначению.</summary>
    [HttpGet("{id:guid}/submissions")]
    public async Task<ActionResult<IReadOnlyList<SubmissionDto>>> Submissions(Guid id, CancellationToken ct) =>
        Ok(await submissions.GetForAssignmentAsync(id, ct));

    /// <summary>Создаёт черновик новой версии решения.</summary>
    [HttpPost("{id:guid}/submissions"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<SubmissionDto>> CreateSubmission(Guid id, SubmissionContentRequest request, CancellationToken ct)
    {
        var s = await submissions.CreateDraftAsync(id, request, ct);
        return CreatedAtAction("Get", "Submissions", new { id = s.Id, version = "1" }, s);
    }
}

/// <summary>Отправки решений: черновик, ссылки, файлы, отправка на проверку.</summary>
[Route($"{Base}/submissions")]
public sealed class SubmissionsController(ISubmissionService submissions, IAssessmentService assessments) : ApiControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SubmissionDto>> Get(Guid id, CancellationToken ct) => await submissions.GetAsync(id, ct);

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<SubmissionDto>> Update(Guid id, SubmissionContentRequest request, CancellationToken ct) =>
        await submissions.UpdateDraftAsync(id, request, ct);

    [HttpPost("{id:guid}/links"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<SubmissionDto>> AddLink(Guid id, AddLinkRequest request, CancellationToken ct) =>
        Created201(await submissions.AddLinkAsync(id, request, ct));

    [HttpPost("{id:guid}/files"), Authorize(Roles = Roles.Candidate), EnableRateLimiting(ServiceCollectionExtensions.UploadPolicy)]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<SubmissionDto>> AddFile(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest(new ProblemDetails { Title = "File is required", Status = 400 });
        await using var stream = file.OpenReadStream();
        return Created201(await submissions.AddFileAsync(id, stream, file.FileName, file.ContentType, ct));
    }

    [HttpDelete("{id:guid}/attachments/{attachmentId:guid}"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<SubmissionDto>> RemoveAttachment(Guid id, Guid attachmentId, CancellationToken ct) =>
        await submissions.RemoveAttachmentAsync(id, attachmentId, ct);

    [HttpPost("{id:guid}/submit"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<SubmissionDto>> Submit(Guid id, CancellationToken ct) => await submissions.SubmitAsync(id, ct);

    [HttpGet("{id:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid id, Guid attachmentId, CancellationToken ct)
    {
        var file = await submissions.DownloadAsync(id, attachmentId, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Очередь проверки (для проверяющих).</summary>
    [HttpGet("review-queue"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PagedResult<ReviewQueueItemDto>>> Queue([FromQuery] ReviewQueueQuery query, CancellationToken ct) =>
        await submissions.GetReviewQueueAsync(query, ct);

    /// <summary>Проверяющий берёт отправку на проверку — создаётся черновик оценки.</summary>
    [HttpPost("{id:guid}/review"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<AssessmentDto>> StartReview(Guid id, CancellationToken ct) => Created201(await assessments.StartReviewAsync(id, ct));
}

/// <summary>Оценивание решений по критериям.</summary>
[Route($"{Base}/assessments")]
public sealed class AssessmentsController(IAssessmentService service) : ApiControllerBase
{
    /// <summary>Результаты проверок кандидата.</summary>
    [HttpGet("mine"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<PagedResult<AssessmentSummaryDto>>> Mine([FromQuery] AssessmentSearchQuery query, CancellationToken ct) =>
        await service.GetMineAsync(query, ct);

    [HttpGet("evaluated"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PagedResult<AssessmentSummaryDto>>> Evaluated([FromQuery] AssessmentSearchQuery query, CancellationToken ct) =>
        await service.GetEvaluatedAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AssessmentDto>> Get(Guid id, CancellationToken ct) => await service.GetAsync(id, ct);

    [HttpPut("{id:guid}/scores"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<AssessmentDto>> SaveScores(Guid id, SaveScoresRequest request, CancellationToken ct) =>
        await service.SaveScoresAsync(id, request, ct);

    [HttpPost("{id:guid}/complete"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<AssessmentDto>> Complete(Guid id, CompleteAssessmentRequest request, CancellationToken ct) =>
        await service.CompleteAsync(id, request, ct);

    [HttpPost("{id:guid}/request-revision"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<AssessmentDto>> RequestRevision(Guid id, RequestRevisionRequest request, CancellationToken ct) =>
        await service.RequestRevisionAsync(id, request, ct);
}
