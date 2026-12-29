using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SkillProof.Api.Infrastructure;
using SkillProof.Application.Features.Ai;
using SkillProof.Application.Features.Tasks;
using SkillProof.Domain.Common;

namespace SkillProof.Api.Controllers;

/// <summary>
/// AI-помощники (Claude API). Без ключа Anthropic__ApiKey эндпоинты отвечают 503 (code=ai_unavailable); остальное приложение работает.
/// Все ответы — рекомендации, финальное решение принимает человек.
/// </summary>
[Route($"{Base}/ai")]
[EnableRateLimiting(ServiceCollectionExtensions.AiPolicy)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
public sealed class AiController(IAiAssistantService ai) : ApiControllerBase
{
    /// <summary>Включены ли AI-функции на сервере (для показа кнопок в интерфейсе).</summary>
    [HttpGet("status"), DisableRateLimiting]
    public ActionResult<AiStatusDto> Status() => new AiStatusDto(ai.IsEnabled);

    /// <summary>Черновик оценки решения (Evaluator/Admin). Ничего не сохраняет.</summary>
    [HttpPost("assessments/{assessmentId:guid}/suggest"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<AiAssessmentDraftDto>> SuggestAssessment(Guid assessmentId, CancellationToken ct) =>
        await ai.SuggestAssessmentAsync(assessmentId, ct);

    /// <summary>Предварительная проверка своего решения до оценки эксперта (Candidate). Ничего не сохраняет.</summary>
    [HttpPost("submissions/{submissionId:guid}/check"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<AiSolutionCheckDto>> CheckSubmission(Guid submissionId, CancellationToken ct) =>
        await ai.CheckSubmissionAsync(submissionId, ct);

    /// <summary>Ранжирование кандидатов для вакансии по подтверждённым навыкам (Employer/Admin).</summary>
    [HttpPost("vacancies/{vacancyId:guid}/match-candidates"), Authorize(Roles = Roles.EmployerOrAdmin)]
    public async Task<ActionResult<AiCandidateMatchResultDto>> MatchCandidates(Guid vacancyId, CancellationToken ct) =>
        await ai.MatchCandidatesAsync(vacancyId, ct);

    /// <summary>Генерация задания: создаётся черновик (Draft) (Evaluator/Admin).</summary>
    [HttpPost("tasks/generate"), Authorize(Roles = Roles.AdminOrEvaluator)]
    public async Task<ActionResult<PracticalTaskDto>> GenerateTask(AiGenerateTaskRequest request, CancellationToken ct) =>
        Created201(await ai.GenerateTaskAsync(request, ct));

    /// <summary>Подсказки по улучшению профиля (Candidate).</summary>
    [HttpPost("profile/tips"), Authorize(Roles = Roles.Candidate)]
    public async Task<ActionResult<AiProfileTipsDto>> ProfileTips(CancellationToken ct) => await ai.ProfileTipsAsync(ct);
}
