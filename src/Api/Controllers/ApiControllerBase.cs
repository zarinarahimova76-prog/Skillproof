using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;

namespace SkillProof.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public abstract class ApiControllerBase : ControllerBase
{
    protected const string Base = "api/v{version:apiVersion}";
    /// <summary>201 Created с телом ответа (когда у ресурса нет отдельного GET-маршрута).</summary>
    protected static CreatedResult Created201<T>(T value) => new((string?)null, value);
}
