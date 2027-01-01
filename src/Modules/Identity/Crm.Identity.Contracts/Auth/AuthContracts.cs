namespace Crm.Identity.Contracts.Auth;

public sealed record LoginRequest(string Email, string Password, string? TrustedDeviceToken = null);

public sealed record VerifyMfaRequest(
    string ChallengeToken, string Code, bool RememberDevice = false, string? DeviceName = null);

public sealed record RecoveryCodeRequest(string ChallengeToken, string RecoveryCode);

public sealed record StartMfaEnrollmentRequest(string ChallengeToken);

public sealed record ConfirmMfaEnrollmentRequest(
    string ChallengeToken, string Code, bool RememberDevice = false, string? DeviceName = null);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

/// <summary>Where a sign-in attempt stands. Serialised as the values of <see cref="AuthStatus"/>.</summary>
public static class AuthStatus
{
    /// <summary>Signed in. <see cref="AuthResponse.Tokens"/> is set.</summary>
    public const string Authenticated = "authenticated";

    /// <summary>Password accepted; a code from the authenticator app is needed.</summary>
    public const string MfaRequired = "mfa_required";

    /// <summary>Password accepted; the account must set up an authenticator app first.</summary>
    public const string MfaEnrollmentRequired = "mfa_enrollment_required";
}

public sealed record AuthResponse(
    string Status,
    TokenPair? Tokens = null,
    MfaChallenge? Mfa = null,
    TrustedDeviceGrant? TrustedDevice = null,
    IReadOnlyList<string>? RecoveryCodes = null);

/// <param name="AccessToken">Bearer token for API calls. Short-lived.</param>
/// <param name="RefreshToken">Single-use token that renews the session. Expires when the session goes idle.</param>
/// <param name="SessionExpiresAt">When the session ends regardless of activity.</param>
public sealed record TokenPair(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    DateTimeOffset SessionExpiresAt);

/// <param name="RememberDeviceDays">Days a device can be remembered; 0 when the option is off.</param>
public sealed record MfaChallenge(string ChallengeToken, DateTimeOffset ExpiresAt, int RememberDeviceDays);

/// <summary>Returned once, after "remember this device". The client keeps the token and sends it at the next sign-in.</summary>
public sealed record TrustedDeviceGrant(string Token, DateTimeOffset ExpiresAt);

/// <param name="SharedKey">The authenticator key, formatted for typing by hand.</param>
/// <param name="AuthenticatorUri">An otpauth:// URI to show as a QR code.</param>
public sealed record MfaSetupResponse(string SharedKey, string AuthenticatorUri);
