namespace SkillProof.Application.Features.Auth;

public interface IAuthService
{
    Task<RegisterResponse> RegisterCandidateAsync(RegisterRequest request, CancellationToken ct);
    Task<RegisterResponse> RegisterEmployerAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<AuthResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken ct);
    AuthConfigDto GetConfig();
    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct);
    Task LogoutAsync(LogoutRequest request, CancellationToken ct);
    Task LogoutAllAsync(CancellationToken ct);
    Task<CurrentUserDto> GetCurrentUserAsync(CancellationToken ct);
    Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct);
    Task ResendConfirmationAsync(EmailRequest request, CancellationToken ct);
    Task ForgotPasswordAsync(EmailRequest request, CancellationToken ct);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct);
}
