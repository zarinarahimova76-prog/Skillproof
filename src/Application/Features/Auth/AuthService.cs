using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Domain.Common;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Auth;

internal sealed class AuthService(
    IAppDbContext db,
    UserManager<ApplicationUser> userManager,
    ITokenService tokens,
    IEmailSender email,
    IGoogleTokenVerifier google,
    ITransactionRunner tx,
    ICurrentUser currentUser,
    IAuditService audit,
    TimeProvider clock,
    IOptions<AuthOptions> options,
    ILogger<AuthService> logger) : IAuthService
{
    private readonly AuthOptions _options = options.Value;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<RegisterResponse> RegisterCandidateAsync(RegisterRequest request, CancellationToken ct) =>
        RegisterAsync(request, Roles.Candidate, ct);

    public Task<RegisterResponse> RegisterEmployerAsync(RegisterRequest request, CancellationToken ct) =>
        RegisterAsync(request, Roles.Employer, ct);

    private async Task<RegisterResponse> RegisterAsync(RegisterRequest request, string role, CancellationToken ct)
    {
        var emailAddress = request.Email.Trim();
        var user = new ApplicationUser
        {
            Email = emailAddress,
            UserName = emailAddress,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            EmailConfirmed = false
        };

        // Пользователь, роль и профиль создаются атомарно.
        await tx.ExecuteAsync(async token =>
        {
            var created = await userManager.CreateAsync(user, request.Password);
            if (!created.Succeeded) throw ToException(created);

            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded) throw ToException(roleResult);

            AddProfile(user, role);

            audit.Log("user.registered", nameof(ApplicationUser), user.Id, $"role={role}");
            await db.SaveChangesAsync(token);
        }, ct);

        await SendConfirmationEmailAsync(user, ct);
        return new RegisterResponse(user.Id, user.Email!, _options.RequireConfirmedEmail);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        // Одинаковое сообщение для всех причин отказа — не раскрываем существование аккаунта.
        const string invalid = "Invalid email or password.";
        if (user is null) throw new UnauthorizedAppException(invalid);

        if (await userManager.IsLockedOutAsync(user))
            throw new UnauthorizedAppException("Account is temporarily locked. Try again later.");

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            throw new UnauthorizedAppException(invalid);
        }

        if (!user.IsActive) throw new UnauthorizedAppException("Account is deactivated.");
        if (_options.RequireConfirmedEmail && !user.EmailConfirmed)
            throw new UnauthorizedAppException("Email address is not confirmed.");

        await userManager.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = Now;
        await userManager.UpdateAsync(user);

        var response = await IssueTokensAsync(user, Guid.NewGuid(), ct);
        return response;
    }

    public AuthConfigDto GetConfig() =>
        new(string.IsNullOrWhiteSpace(_options.GoogleClientId) ? null : _options.GoogleClientId.Trim());

    public async Task<AuthResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken ct)
    {
        var identity = await google.VerifyAsync(request.Credential, ct)
                       ?? throw new UnauthorizedAppException("Google sign-in failed. Try again.");

        // Блокировка после неверных паролей здесь не мешает: человека подтвердил Google.
        var user = await userManager.FindByLoginAsync(GoogleProvider, identity.Subject);
        if (user is null)
        {
            var existing = await userManager.FindByEmailAsync(identity.Email);
            if (existing is not null && !identity.OwnsAddress)
                throw new ConflictException("An account with this email already exists. Sign in with your password.");
            if (existing is { IsActive: false }) throw new UnauthorizedAppException("Account is deactivated.");
            if (existing is null && request.AccountType is null) throw new AccountTypeRequiredException();

            user = await tx.ExecuteAsync(async token =>
            {
                var linked = existing is null
                    ? await CreateGoogleUserAsync(identity, request.AccountType == "employer" ? Roles.Employer : Roles.Candidate)
                    : await ConfirmOwnerAsync(existing, token);
                Ensure(await userManager.AddLoginAsync(linked, new UserLoginInfo(GoogleProvider, identity.Subject, GoogleProvider)));
                audit.Log("user.google_linked", nameof(ApplicationUser), linked.Id);
                await db.SaveChangesAsync(token);
                return linked;
            }, ct);
        }

        if (!user.IsActive) throw new UnauthorizedAppException("Account is deactivated.");
        user.LastLoginAt = Now;
        await userManager.UpdateAsync(user);
        return await IssueTokensAsync(user, Guid.NewGuid(), ct);
    }

    private const string GoogleProvider = "Google";

    private async Task<ApplicationUser> CreateGoogleUserAsync(GoogleIdentity identity, string role)
    {
        static string Cut(string value) => value.Trim() is var v && v.Length > 100 ? v[..100] : v;
        var user = new ApplicationUser
        {
            Email = identity.Email,
            UserName = identity.Email,
            FirstName = Cut(identity.FirstName),
            LastName = Cut(identity.LastName),
            EmailConfirmed = true
        };
        Ensure(await userManager.CreateAsync(user));
        Ensure(await userManager.AddToRoleAsync(user, role));
        AddProfile(user, role);
        audit.Log("user.registered", nameof(ApplicationUser), user.Id, $"role={role}; google");
        return user;
    }

    /// <summary>
    /// Адрес не был подтверждён, значит аккаунт мог завести посторонний. Владельца подтвердил Google,
    /// поэтому прежний пароль и сеансы больше не действуют.
    /// </summary>
    private async Task<ApplicationUser> ConfirmOwnerAsync(ApplicationUser user, CancellationToken ct)
    {
        if (user.EmailConfirmed) return user;
        user.EmailConfirmed = true;
        user.PasswordHash = null;
        Ensure(await userManager.UpdateSecurityStampAsync(user));
        await RevokeAllForUserAsync(user.Id, "google-linked", ct);
        return user;
    }

    private void AddProfile(ApplicationUser user, string role)
    {
        if (role == Roles.Candidate)
            db.CandidateProfiles.Add(new CandidateProfile { UserId = user.Id });
        else
            db.EmployerProfiles.Add(new EmployerProfile { UserId = user.Id });
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw ToException(result);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var hash = Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                     ?? throw new UnauthorizedAppException("Invalid refresh token.");

        if (stored.RevokedAt is not null)
        {
            // Повторное использование отозванного токена — признак кражи: отзываем всё семейство.
            await RevokeFamilyAsync(stored.FamilyId, "reuse detected", ct);
            logger.LogWarning("Refresh token reuse detected for user {UserId}", stored.UserId);
            throw new UnauthorizedAppException("Invalid refresh token.");
        }

        if (stored.ExpiresAt <= Now) throw new UnauthorizedAppException("Refresh token expired.");

        var user = await userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive) throw new UnauthorizedAppException("Account is unavailable.");

        return await tx.ExecuteAsync(async token =>
        {
            var response = await IssueTokensAsync(user, stored.FamilyId, token);
            stored.RevokedAt = Now;
            stored.RevokedByIp = currentUser.IpAddress;
            stored.ReasonRevoked = "rotated";
            stored.ReplacedByTokenHash = Hash(response.RefreshToken);
            await db.SaveChangesAsync(token);
            return response;
        }, ct);
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var hash = Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.UserId == userId, ct);
        if (stored is null || stored.RevokedAt is not null) return; // идемпотентно

        stored.RevokedAt = Now;
        stored.RevokedByIp = currentUser.IpAddress;
        stored.ReasonRevoked = "logout";
        audit.Log("user.logout", nameof(ApplicationUser), userId);
        await db.SaveChangesAsync(ct);
    }

    public async Task LogoutAllAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        await RevokeAllForUserAsync(userId, "logout-all", ct);
        audit.Log("user.logout_all", nameof(ApplicationUser), userId);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new UnauthorizedAppException("User no longer exists.");
        return await BuildCurrentUserAsync(user, ct);
    }

    public async Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(request.UserId.ToString())
                   ?? throw new BusinessRuleException("Invalid confirmation link.");
        if (user.EmailConfirmed) return;

        var result = await userManager.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded) throw new BusinessRuleException("Invalid or expired confirmation token.");

        audit.Log("user.email_confirmed", nameof(ApplicationUser), user.Id);
        await db.SaveChangesAsync(ct);
    }

    public async Task ResendConfirmationAsync(EmailRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.EmailConfirmed || !user.IsActive) return; // не раскрываем состояние аккаунта
        await SendConfirmationEmailAsync(user, ct);
    }

    public async Task ForgotPasswordAsync(EmailRequest request, CancellationToken ct)
    {
        // Проверка до поиска пользователя: ответ одинаков для всех адресов.
        if (!email.CanDeliver) throw new EmailUnavailableException();

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive) return;

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = $"{_options.FrontendBaseUrl.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        await email.SendAsync(user.Email!, AuthEmails.ResetSubject, AuthEmails.Reset(link), ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim())
                   ?? throw new BusinessRuleException("Invalid or expired reset token.");

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code.StartsWith("Password", StringComparison.Ordinal)))
                throw ToException(result);
            throw new BusinessRuleException("Invalid or expired reset token.");
        }

        await RevokeAllForUserAsync(user.Id, "password-reset", ct);
        audit.Log("user.password_reset", nameof(ApplicationUser), user.Id);
        await db.SaveChangesAsync(ct);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new UnauthorizedAppException("User no longer exists.");

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "PasswordMismatch"))
                throw new ValidationFailedException(nameof(request.CurrentPassword), "Current password is incorrect.");
            throw ToException(result);
        }

        await RevokeAllForUserAsync(user.Id, "password-changed", ct);
        audit.Log("user.password_changed", nameof(ApplicationUser), user.Id);
        await db.SaveChangesAsync(ct);
    }

    // ---------- helpers ----------

    private async Task<AuthResponse> IssueTokensAsync(ApplicationUser user, Guid familyId, CancellationToken ct)
    {
        var roles = await userManager.GetRolesAsync(user);
        var access = tokens.CreateAccessToken(user, roles);

        var raw = tokens.GenerateRefreshToken();
        var expires = Now.AddDays(_options.RefreshTokenDays);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = Hash(raw),
            CreatedAt = Now,
            ExpiresAt = expires,
            CreatedByIp = currentUser.IpAddress
        });
        await db.SaveChangesAsync(ct);

        return new AuthResponse(access.Token, access.ExpiresAt, raw, expires, await BuildCurrentUserAsync(user, ct));
    }

    private async Task<CurrentUserDto> BuildCurrentUserAsync(ApplicationUser user, CancellationToken ct)
    {
        var roles = (await userManager.GetRolesAsync(user)).ToList();
        var candidateId = await db.CandidateProfiles.Where(p => p.UserId == user.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        var employerId = await db.EmployerProfiles.Where(p => p.UserId == user.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        return new CurrentUserDto(user.Id, user.Email!, user.FirstName, user.LastName, user.EmailConfirmed, roles, candidateId, employerId);
    }

    private async Task SendConfirmationEmailAsync(ApplicationUser user, CancellationToken ct)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = $"{_options.FrontendBaseUrl.TrimEnd('/')}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(token)}";
        await email.SendAsync(user.Email!, AuthEmails.ConfirmSubject, AuthEmails.Confirm(link), ct);
    }

    private async Task RevokeFamilyAsync(Guid familyId, string reason, CancellationToken ct)
    {
        var active = await db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in active) { t.RevokedAt = Now; t.ReasonRevoked = reason; t.RevokedByIp = currentUser.IpAddress; }
        await db.SaveChangesAsync(ct);
    }

    internal async Task RevokeAllForUserAsync(Guid userId, string reason, CancellationToken ct)
    {
        var active = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in active) { t.RevokedAt = Now; t.ReasonRevoked = reason; t.RevokedByIp = currentUser.IpAddress; }
    }

    internal static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    internal static AppException ToException(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            return new ConflictException("A user with this email already exists.");

        var errors = result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "Password" : "Email")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
        return new ValidationFailedException(errors);
    }
}
