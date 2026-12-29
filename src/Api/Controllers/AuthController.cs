using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SkillProof.Api.Infrastructure;
using SkillProof.Application.Features.Auth;

namespace SkillProof.Api.Controllers;

/// <summary>Регистрация, вход, токены, подтверждение email и управление паролем.</summary>
[Route($"{Base}/auth")]
public sealed class AuthController(IAuthService auth) : ApiControllerBase
{
    [HttpPost("register/candidate"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<RegisterResponse>> RegisterCandidate(RegisterRequest request, CancellationToken ct) =>
        Created201(await auth.RegisterCandidateAsync(request, ct));

    [HttpPost("register/employer"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<RegisterResponse>> RegisterEmployer(RegisterRequest request, CancellationToken ct) =>
        Created201(await auth.RegisterEmployerAsync(request, ct));

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct) =>
        await auth.LoginAsync(request, ct);

    /// <summary>Открытые настройки входа для интерфейса.</summary>
    [HttpGet("config"), AllowAnonymous]
    public ActionResult<AuthConfigDto> Config() => auth.GetConfig();

    /// <summary>Вход или регистрация через Google.</summary>
    [HttpPost("google"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<ActionResult<AuthResponse>> Google(GoogleLoginRequest request, CancellationToken ct) =>
        await auth.LoginWithGoogleAsync(request, ct);

    [HttpPost("refresh"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken ct) =>
        await auth.RefreshAsync(request, ct);

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request, ct);
        return NoContent();
    }

    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutAll(CancellationToken ct)
    {
        await auth.LogoutAllAsync(ct);
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken ct) => await auth.GetCurrentUserAsync(ct);

    [HttpPost("confirm-email"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, CancellationToken ct)
    {
        await auth.ConfirmEmailAsync(request, ct);
        return NoContent();
    }

    [HttpPost("resend-confirmation"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<IActionResult> ResendConfirmation(EmailRequest request, CancellationToken ct)
    {
        await auth.ResendConfirmationAsync(request, ct);
        return Accepted();
    }

    [HttpPost("forgot-password"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<IActionResult> ForgotPassword(EmailRequest request, CancellationToken ct)
    {
        await auth.ForgotPasswordAsync(request, ct);
        return Accepted();
    }

    [HttpPost("reset-password"), AllowAnonymous, EnableRateLimiting(ServiceCollectionExtensions.AuthPolicy)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(request, ct);
        return NoContent();
    }
}
