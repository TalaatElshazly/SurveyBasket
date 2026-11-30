using SurveyBasket.Application.Features.Account.Contracts;
using SurveyBasket.Application.Features.Auth.Contracts;
using SurveyBasket.Application.Features.Roles.Contracts;
using SurveyBasket.Application.Features.Users.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Entities;

namespace SurveyBasket.Application.Abstractions.Services;

public interface ICurrentUserService
{
    string? UserId { get; }
    string? Email { get; }
}

public interface ISecurityAuditService
{
    Task LogAuthEventAsync(
        string eventType,
        string? attemptedIdentifier,
        bool isSuccess,
        AuthFailureReason? failureReason = null,
        string? userId = null,
        string? details = null,
        CancellationToken cancellationToken = default);
}

public interface IAuthIdentityService
{
    Task<Result> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<Result<AuthResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task<Result> RevokeTokenAsync(RevokeTokenRequest request, CancellationToken cancellationToken = default);
}

public interface IAccountService
{
    Task<Result<UserProfileResponse>> GetProfileAsync(string userId, CancellationToken cancellationToken = default);
    Task<Result> UpdateProfileAsync(string userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task<Result> ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);
}

public interface IUserManagementService
{
    Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result<UserResponse>> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Result<UserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(string id, UpdateUserRequest request, CancellationToken cancellationToken = default);
    Task<Result> ToggleStatusAsync(string id, CancellationToken cancellationToken = default);
    Task<Result> UnlockAsync(string id, CancellationToken cancellationToken = default);
}

public interface IRoleManagementService
{
    Task<IReadOnlyList<RoleResponse>> GetAllAsync(bool includeDisabled = false, CancellationToken cancellationToken = default);
    Task<Result<RoleDetailResponse>> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Result<RoleDetailResponse>> CreateAsync(RoleRequest request, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(string id, RoleRequest request, CancellationToken cancellationToken = default);
    Task<Result> ToggleStatusAsync(string id, CancellationToken cancellationToken = default);
}
