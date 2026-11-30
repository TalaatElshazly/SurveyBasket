using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SurveyBasket.Application.Abstractions.Services;
using SurveyBasket.Application.Features.Account.Contracts;
using SurveyBasket.Application.Features.Auth.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Constants;
using SurveyBasket.Domain.Entities;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Infrastructure.Identity;
using SurveyBasket.Infrastructure.Persistence;

namespace SurveyBasket.Infrastructure.Services;

internal sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    public string? UserId => httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? Email => httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email);
}

internal sealed class SecurityAuditService(
    IServiceScopeFactory scopeFactory,
    IHttpContextAccessor httpContextAccessor,
    ILogger<SecurityAuditService> logger) : ISecurityAuditService
{
    public async Task LogAuthEventAsync(
        string eventType,
        string? attemptedIdentifier,
        bool isSuccess,
        AuthFailureReason? failureReason = null,
        string? userId = null,
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        var context = httpContextAccessor.HttpContext;
        var request = context?.Request;
        var ipAddress = context?.Connection.RemoteIpAddress?.ToString();
        var userAgent = request?.Headers.UserAgent.ToString();
        var clientBrowser = request?.Headers["Sec-CH-UA"].ToString();
        var clientPlatform = request?.Headers["Sec-CH-UA-Platform"].ToString();
        bool? isMobile = null;

        var mobileHint = request?.Headers["Sec-CH-UA-Mobile"].ToString();
        if (!string.IsNullOrEmpty(mobileHint))
        {
            isMobile = mobileHint.Contains("?1", StringComparison.Ordinal);
        }

        if (string.IsNullOrEmpty(clientBrowser) && !string.IsNullOrEmpty(userAgent))
        {
            clientBrowser = userAgent.Length > 100 ? userAgent[..100] : userAgent;
            isMobile = userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
                       || userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)
                       || userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase);

            clientPlatform = userAgent switch
            {
                _ when userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase) => "iOS",
                _ when userAgent.Contains("HarmonyOS", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("OpenHarmony", StringComparison.OrdinalIgnoreCase) => "HarmonyOS",
                _ when userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase) => "Android",
                _ when userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase) => "Windows",
                _ when userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase) => "macOS",
                _ when userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase) => "Linux",
                _ => "Other"
            };
        }

        if (!string.IsNullOrEmpty(userAgent))
        {
            if (userAgent.Contains("FBAN", StringComparison.Ordinal) || userAgent.Contains("FBAV", StringComparison.Ordinal) || userAgent.Contains("FB_IAB", StringComparison.Ordinal))
                clientBrowser = "Facebook In-App Browser";
            else if (userAgent.Contains("LinkedInApp", StringComparison.Ordinal))
                clientBrowser = "LinkedIn In-App Browser";
            else if (userAgent.Contains("Instagram", StringComparison.Ordinal))
                clientBrowser = "Instagram In-App Browser";
            else if (userAgent.Contains("TikTok", StringComparison.Ordinal) || userAgent.Contains("BytedanceWebview", StringComparison.Ordinal) || userAgent.Contains("musical_ly", StringComparison.Ordinal))
                clientBrowser = "TikTok In-App Browser";
            else if (userAgent.Contains("wv)", StringComparison.Ordinal) || userAgent.Contains("WebView", StringComparison.Ordinal))
                clientBrowser = "Generic In-App WebView";

            if (string.IsNullOrWhiteSpace(clientBrowser)) clientBrowser = "Unknown";
            if (string.IsNullOrWhiteSpace(clientPlatform)) clientPlatform = "Unknown";
        }

        var auditLog = new SecurityAuditLog
        {
            EventType = eventType,
            IsSuccess = isSuccess,
            FailureReason = failureReason,
            Severity = DetermineSeverity(isSuccess, failureReason),
            UserId = userId,
            AttemptedIdentifier = attemptedIdentifier,
            IpAddress = ipAddress,
            HttpMethod = request?.Method,
            Path = request?.Path.ToString(),
            TraceId = Activity.Current?.Id ?? context?.TraceIdentifier,
            UserAgent = userAgent,
            ClientBrowser = clientBrowser?.Replace("\"", string.Empty, StringComparison.Ordinal),
            ClientPlatform = clientPlatform?.Replace("\"", string.Empty, StringComparison.Ordinal),
            IsMobile = isMobile,
            Details = details
        };

        await PersistInIsolatedScopeAsync(auditLog, cancellationToken);
    }

    private async Task PersistInIsolatedScopeAsync(SecurityAuditLog auditLog, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var auditDbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await auditDbContext.SecurityAuditLogs.AddAsync(auditLog, cancellationToken);
            await auditDbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to persist security audit log for event {EventType}", auditLog.EventType);
        }
    }

    private static AuditSeverity DetermineSeverity(bool isSuccess, AuthFailureReason? reason) =>
        isSuccess
            ? AuditSeverity.Info
            : reason is AuthFailureReason.RefreshTokenReused or AuthFailureReason.InvalidAccessToken or AuthFailureReason.LockedOut
                ? AuditSeverity.Critical
                : AuditSeverity.Warning;
}

internal sealed class AuthIdentityService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext dbContext,
    IJwtProvider jwtProvider,
    IOptions<JwtOptions> jwtOptions,
    ISecurityAuditService auditService) : IAuthIdentityService
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    public async Task<Result> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        if (await userManager.Users.AnyAsync(u => u.Email == request.Email, cancellationToken))
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.Register,
                request.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.RegistrationFailed,
                details: "DuplicateEmail",
                cancellationToken: cancellationToken);
            return Result.Failure(UserErrors.DuplicatedEmail);
        }

        if (await userManager.Users.AnyAsync(u => u.UserName == request.UserName, cancellationToken))
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.Register,
                request.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.RegistrationFailed,
                details: "DuplicateUserName",
                cancellationToken: cancellationToken);
            return Result.Failure(UserErrors.DuplicatedUserName);
        }

        var user = new ApplicationUser
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            UserName = request.UserName.Trim(),
            Email = request.Email.Trim(),
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var error = result.Errors.First();
            await auditService.LogAuthEventAsync(
                SecurityEvents.Register,
                request.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.RegistrationFailed,
                details: error.Code,
                cancellationToken: cancellationToken);

            return Result.Failure(Error.Validation(error.Code, error.Description));
        }

        await userManager.AddToRoleAsync(user, DefaultRoles.Member);
        await auditService.LogAuthEventAsync(
            SecurityEvents.Register,
            request.Email,
            isSuccess: true,
            userId: user.Id,
            cancellationToken: cancellationToken);

        return Result.Success();
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.Users
            .Include(x => x.RefreshTokens)
            .SingleOrDefaultAsync(x => x.Email == request.Email, cancellationToken);

        if (user is null)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.Login,
                request.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.UserNotFound,
                cancellationToken: cancellationToken);
            return Result.Failure<AuthResponse>(UserErrors.InvalidCredentials);
        }

        if (user.IsDisabled)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.Login,
                request.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.DisabledUser,
                userId: user.Id,
                cancellationToken: cancellationToken);
            return Result.Failure<AuthResponse>(UserErrors.DisabledUser);
        }

        var signInResult = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!signInResult.Succeeded)
        {
            var (reason, error) = signInResult switch
            {
                { IsNotAllowed: true } => (AuthFailureReason.EmailNotConfirmed, UserErrors.EmailNotConfirmed),
                { IsLockedOut: true } => (AuthFailureReason.LockedOut, UserErrors.LockedOut),
                _ => (AuthFailureReason.InvalidPassword, UserErrors.InvalidCredentials)
            };

            await auditService.LogAuthEventAsync(
                SecurityEvents.Login,
                request.Email,
                isSuccess: false,
                failureReason: reason,
                userId: user.Id,
                cancellationToken: cancellationToken);

            return Result.Failure<AuthResponse>(error);
        }

        var response = await IssueTokensAsync(user, cancellationToken);

        await auditService.LogAuthEventAsync(
            SecurityEvents.Login,
            request.Email,
            isSuccess: true,
            userId: user.Id,
            cancellationToken: cancellationToken);

        return Result.Success(response);
    }

    public async Task<Result<AuthResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var userId = jwtProvider.ValidateAndGetUserId(request.Token);
        if (userId is null)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.TokenRefresh,
                null,
                isSuccess: false,
                failureReason: AuthFailureReason.InvalidAccessToken,
                cancellationToken: cancellationToken);
            return Result.Failure<AuthResponse>(UserErrors.InvalidTokens);
        }

        var user = await userManager.Users
            .Include(x => x.RefreshTokens)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.TokenRefresh,
                null,
                isSuccess: false,
                failureReason: AuthFailureReason.UserNotFound,
                userId: userId,
                cancellationToken: cancellationToken);
            return Result.Failure<AuthResponse>(UserErrors.InvalidTokens);
        }

        if (user.IsDisabled)
        {
            return Result.Failure<AuthResponse>(UserErrors.DisabledUser);
        }

        if (user.LockoutEnd > DateTimeOffset.UtcNow)
        {
            return Result.Failure<AuthResponse>(UserErrors.LockedOut);
        }

        var hashedToken = HashToken(request.RefreshToken);
        var existingRefreshToken = user.RefreshTokens.SingleOrDefault(t => t.Token == hashedToken);

        if (existingRefreshToken is null)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.TokenRefresh,
                user.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.RefreshTokenNotFound,
                userId: user.Id,
                cancellationToken: cancellationToken);
            return Result.Failure<AuthResponse>(UserErrors.InvalidTokens);
        }

        if (!existingRefreshToken.IsActive)
        {
            if (existingRefreshToken.RevokedOn is not null)
            {
                foreach (var activeToken in user.RefreshTokens.Where(t => t.IsActive))
                {
                    activeToken.RevokedOn = DateTime.UtcNow;
                }

                await userManager.UpdateAsync(user);
                await auditService.LogAuthEventAsync(
                    SecurityEvents.TokenRefresh,
                    user.Email,
                    isSuccess: false,
                    failureReason: AuthFailureReason.RefreshTokenReused,
                    userId: user.Id,
                    details: "Reuse of revoked refresh token detected. All active sessions revoked.",
                    cancellationToken: cancellationToken);
            }
            else
            {
                await auditService.LogAuthEventAsync(
                    SecurityEvents.TokenRefresh,
                    user.Email,
                    isSuccess: false,
                    failureReason: AuthFailureReason.RefreshTokenExpired,
                    userId: user.Id,
                    cancellationToken: cancellationToken);
            }

            return Result.Failure<AuthResponse>(UserErrors.InvalidTokens);
        }

        existingRefreshToken.RevokedOn = DateTime.UtcNow;
        var response = await IssueTokensAsync(user, cancellationToken);

        await auditService.LogAuthEventAsync(
            SecurityEvents.TokenRefresh,
            user.Email,
            isSuccess: true,
            userId: user.Id,
            cancellationToken: cancellationToken);

        return Result.Success(response);
    }

    public async Task<Result> RevokeTokenAsync(RevokeTokenRequest request, CancellationToken cancellationToken = default)
    {
        var hashedToken = HashToken(request.RefreshToken);

        var user = await userManager.Users
            .Include(x => x.RefreshTokens)
            .SingleOrDefaultAsync(x => x.RefreshTokens.Any(t => t.Token == hashedToken), cancellationToken);

        if (user is null)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.TokenRevoke,
                null,
                isSuccess: false,
                failureReason: AuthFailureReason.RefreshTokenNotFound,
                cancellationToken: cancellationToken);
            return Result.Failure(UserErrors.InvalidTokens);
        }

        var refreshToken = user.RefreshTokens.SingleOrDefault(t => t.Token == hashedToken);
        if (refreshToken is null || !refreshToken.IsActive)
        {
            await auditService.LogAuthEventAsync(
                SecurityEvents.TokenRevoke,
                user.Email,
                isSuccess: false,
                failureReason: AuthFailureReason.RefreshTokenReused,
                userId: user.Id,
                cancellationToken: cancellationToken);
            return Result.Failure(UserErrors.InvalidTokens);
        }

        refreshToken.RevokedOn = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        await auditService.LogAuthEventAsync(
            SecurityEvents.TokenRevoke,
            user.Email,
            isSuccess: true,
            userId: user.Id,
            cancellationToken: cancellationToken);

        return Result.Success();
    }

    private async Task<AuthResponse> IssueTokensAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(user, cancellationToken);
        var (jwtToken, expiresInSeconds) = jwtProvider.GenerateToken(user, roles, permissions);

        var rawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshTokenExpiration = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenExpiryDays);

        user.RefreshTokens.Add(new RefreshToken
        {
            Token = HashToken(rawRefreshToken),
            ExpiresOn = refreshTokenExpiration
        });

        var cutoff = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenCutoffDays);
        user.RefreshTokens.RemoveAll(t => !t.IsActive && (t.RevokedOn ?? t.ExpiresOn) < cutoff);

        await userManager.UpdateAsync(user);

        return new AuthResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.UserName ?? string.Empty,
            user.FirstName,
            user.LastName,
            jwtToken,
            expiresInSeconds,
            rawRefreshToken,
            refreshTokenExpiration);
    }

    private async Task<(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions)> GetUserRolesAndPermissionsAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var userRoles = await (
            from ur in dbContext.UserRoles
            join r in dbContext.Roles on ur.RoleId equals r.Id
            where ur.UserId == user.Id && !r.IsDeleted
            select new { r.Id, r.Name })
            .ToListAsync(cancellationToken);

        var roleIds = userRoles.Select(r => r.Id).ToList();
        var roleNames = userRoles.Where(r => r.Name is not null).Select(r => r.Name!).ToList();

        var permissions = await dbContext.RoleClaims
            .Where(rc => roleIds.Contains(rc.RoleId) && rc.ClaimType == Permissions.Type && rc.ClaimValue != null)
            .Select(rc => rc.ClaimValue!)
            .Distinct()
            .ToListAsync(cancellationToken);

        return (roleNames, permissions);
    }

    private string HashToken(string token)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_jwtOptions.Key);
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, tokenBytes));
    }
}

internal sealed class AccountService(UserManager<ApplicationUser> userManager) : IAccountService
{
    public async Task<Result<UserProfileResponse>> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserProfileResponse(u.Email ?? string.Empty, u.UserName ?? string.Empty, u.FirstName, u.LastName))
            .SingleOrDefaultAsync(cancellationToken);

        return user is null
            ? Result.Failure<UserProfileResponse>(UserErrors.NotFound)
            : Result.Success(user);
    }

    public async Task<Result> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        await userManager.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.FirstName, request.FirstName.Trim())
                .SetProperty(u => u.LastName, request.LastName.Trim()),
                cancellationToken);

        return Result.Success();
    }

    public async Task<Result> ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            var error = result.Errors.First();
            return Result.Failure(Error.Validation(error.Code, error.Description));
        }

        return Result.Success();
    }
}
