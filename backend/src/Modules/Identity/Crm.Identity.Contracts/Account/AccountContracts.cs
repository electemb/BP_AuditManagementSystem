namespace Crm.Identity.Contracts.Account;

/// <param name="Permissions">Permission name to scope ("All" or "Own"). Drives what the UI shows; the API still enforces it.</param>
public sealed record ProfileResponse(
    Guid Id,
    string Email,
    string FullName,
    string UserType,
    IReadOnlyList<string> Roles,
    IReadOnlyDictionary<string, string> Permissions,
    bool MfaEnabled,
    bool MfaRequired,
    int RecoveryCodesLeft,
    DateTimeOffset? PasswordChangedAt);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record EnableMfaRequest(string Code);

/// <summary>Sensitive changes ask for the password again.</summary>
public sealed record ConfirmPasswordRequest(string Password);

public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

public sealed record TrustedDeviceResponse(
    Guid Id, string Name, string? IpAddress, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, DateTimeOffset ExpiresAt);

public sealed record SessionResponse(
    Guid Id,
    string ClientType,
    string? IpAddress,
    string? UserAgent,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset ExpiresAt,
    bool IsCurrent);
