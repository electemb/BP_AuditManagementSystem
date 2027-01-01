namespace Crm.Identity.Domain.Events;

public enum SecurityEventType
{
    SignInSucceeded = 1,
    SignInFailed = 2,
    AccountLockedOut = 3,
    MfaChallengeFailed = 4,
    MfaEnabled = 5,
    MfaDisabled = 6,
    MfaReset = 7,
    RecoveryCodeUsed = 8,
    RecoveryCodesRegenerated = 9,
    DeviceTrusted = 10,
    DeviceRevoked = 11,
    SessionRevoked = 12,
    RefreshTokenReuse = 13,
    PasswordChanged = 14,
    PasswordResetRequested = 15,
    PasswordReset = 16,
    UserInvited = 17,
    UserRolesChanged = 18,
    UserStatusChanged = 19,
    SecurityPolicyChanged = 20,
    SignedOut = 21,
}

/// <summary>
/// An append-only record of something security-relevant (SRS section 5.5). Never updated or
/// deleted by the application. Must not contain passwords, codes or tokens.
/// </summary>
public sealed class SecurityEvent
{
    public const int DetailMaxLength = 500;
    public const int EmailMaxLength = 256;

    private SecurityEvent()
    {
    }

    public Guid Id { get; private set; }

    public SecurityEventType Type { get; private set; }

    /// <summary>The account the event is about. Null when a sign-in named an unknown email.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>The user who caused the event when it was not the subject, such as an administrator.</summary>
    public Guid? ActorId { get; private set; }

    public string? Email { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public string? Detail { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static SecurityEvent Record(
        SecurityEventType type,
        Guid? userId,
        DateTimeOffset now,
        string? email = null,
        Guid? actorId = null,
        string? ipAddress = null,
        string? userAgent = null,
        string? detail = null) => new()
        {
            Id = Guid.CreateVersion7(now),
            Type = type,
            UserId = userId,
            ActorId = actorId,
            Email = Truncate(email, EmailMaxLength),
            IpAddress = ipAddress,
            UserAgent = Truncate(userAgent, 400),
            Detail = Truncate(detail, DetailMaxLength),
            OccurredAt = now,
        };

    private static string? Truncate(string? value, int maxLength) =>
        value is not null && value.Length > maxLength ? value[..maxLength] : value;
}
