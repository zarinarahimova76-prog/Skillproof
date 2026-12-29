namespace SkillProof.Application.Features.Auth;

public sealed record RegisterRequest(string Email, string Password, string FirstName, string LastName);
public sealed record RegisterResponse(Guid UserId, string Email, bool RequiresEmailConfirmation);
public sealed record LoginRequest(string Email, string Password);
/// <param name="Credential">ID-токен, полученный от кнопки Google.</param>
/// <param name="AccountType">candidate или employer; нужен только при первом входе.</param>
public sealed record GoogleLoginRequest(string Credential, string? AccountType);
public sealed record AuthConfigDto(string? GoogleClientId);
public sealed record RefreshRequest(string RefreshToken);
public sealed record LogoutRequest(string RefreshToken);
public sealed record ConfirmEmailRequest(Guid UserId, string Token);
public sealed record EmailRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record CurrentUserDto(
    Guid Id, string Email, string FirstName, string LastName, bool EmailConfirmed,
    IReadOnlyList<string> Roles, Guid? CandidateProfileId, Guid? EmployerProfileId);

public sealed record AuthResponse(
    string AccessToken, DateTime AccessTokenExpiresAt,
    string RefreshToken, DateTime RefreshTokenExpiresAt,
    CurrentUserDto User);
