namespace SurveyBasket.Domain.Entities;

public enum AuditSeverity
{
    Info = 0,
    Warning = 1,
    Critical = 2
}

public enum AuthFailureReason
{
    UserNotFound = 0,
    InvalidPassword = 1,
    LockedOut = 2,
    DisabledUser = 3,
    EmailNotConfirmed = 4,
    InvalidAccessToken = 5,
    RefreshTokenNotFound = 6,
    RefreshTokenReused = 7,
    RefreshTokenExpired = 8,
    RegistrationFailed = 9
}

public static class SecurityEvents
{
    public const string Register = "auth.register";
    public const string Login = "auth.login";
    public const string TokenRefresh = "auth.token.refresh";
    public const string TokenRevoke = "auth.token.revoke";
    public const string AccessDenied = "authz.access_denied";
}

public sealed class SecurityAuditLog
{
    public long Id { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string EventType { get; set; } = string.Empty;
    public bool IsSuccess { get; set; }
    public AuthFailureReason? FailureReason { get; set; }
    public AuditSeverity Severity { get; set; } = AuditSeverity.Info;
    public string? UserId { get; set; }
    public string? AttemptedIdentifier { get; set; }
    public string? IpAddress { get; set; }
    public string? HttpMethod { get; set; }
    public string? Path { get; set; }
    public string? TraceId { get; set; }
    public string? UserAgent { get; set; }
    public string? ClientBrowser { get; set; }
    public string? ClientPlatform { get; set; }
    public bool? IsMobile { get; set; }
    public string? Details { get; set; }
}
