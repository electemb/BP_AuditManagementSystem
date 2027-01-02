using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;

namespace Crm.Identity.Application.Abstractions;

/// <summary>What the API knows about the caller's device. Built by the endpoint layer.</summary>
public sealed record ClientContext(ClientType ClientType, string? IpAddress, string? UserAgent);

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public sealed record ChallengeToken(string Value, DateTimeOffset ExpiresAt);

public enum MfaChallengePurpose
{
    /// <summary>Prove possession of an authenticator that is already set up.</summary>
    Verify,

    /// <summary>Set up an authenticator before the first sign-in can complete.</summary>
    Enroll,
}

public interface ITokenService
{
    AccessToken CreateAccessToken(User user, IEnumerable<string> roles, UserSession session);

    /// <summary>A short-lived proof that the password step succeeded for this user.</summary>
    ChallengeToken CreateMfaChallenge(Guid userId, MfaChallengePurpose purpose);

    /// <summary>The user the challenge was issued to, or null when it is invalid, expired or for another purpose.</summary>
    ValueTask<Guid?> ValidateMfaChallengeAsync(string token, MfaChallengePurpose purpose);
}

/// <param name="Value">Given to the client once and never stored.</param>
/// <param name="Hash">What the server stores and looks up.</param>
public sealed record GeneratedSecret(string Value, string Hash);

/// <summary>Creates and hashes high-entropy secrets: refresh tokens and trusted-device tokens.</summary>
public interface ISecretGenerator
{
    GeneratedSecret Generate();

    string Hash(string secret);
}

/// <summary>
/// Tells the request pipeline whether an access token's session is still alive, so that
/// revoking a session takes effect at once (FR-ADR-07, FR-SCH-12) rather than at token expiry.
/// </summary>
public interface ISessionValidator
{
    ValueTask<bool> IsActiveAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Forget any cached answer for the session. Call after revoking it.</summary>
    void Invalidate(Guid sessionId);
}

/// <summary>Queues a security event; it is written when the unit of work is saved.</summary>
public interface ISecurityEventLog
{
    void Record(
        SecurityEventType type,
        Guid? userId,
        ClientContext? client = null,
        string? email = null,
        Guid? actorId = null,
        string? detail = null);
}

/// <summary>Sends account messages. The notifications module will take this over.</summary>
public interface IIdentityNotifier
{
    Task SendInvitationAsync(User user, Uri setPasswordLink, CancellationToken cancellationToken);

    Task SendPasswordResetAsync(User user, Uri resetLink, CancellationToken cancellationToken);
}
