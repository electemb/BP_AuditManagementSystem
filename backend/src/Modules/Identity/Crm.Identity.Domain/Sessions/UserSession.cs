namespace Crm.Identity.Domain.Sessions;

/// <summary>The kind of application that signed in. Recorded on the session for audit and policy.</summary>
public enum ClientType
{
    /// <summary>The Next.js web application (server-side session).</summary>
    Web = 1,

    /// <summary>A native mobile app for customers or auditors.</summary>
    Mobile = 2,

    /// <summary>Another system calling the API on a user's behalf.</summary>
    Api = 3,
}

public enum RefreshOutcome
{
    Rotated,

    /// <summary>The session has ended: revoked, idle too long, or past its maximum lifetime.</summary>
    SessionEnded,

    /// <summary>An already used refresh token was presented again. The session is now revoked.</summary>
    ReuseDetected,
}

public static class SessionRevocationReasons
{
    public const string SignedOut = "signed_out";
    public const string RevokedByUser = "revoked_by_user";
    public const string RevokedByAdmin = "revoked_by_admin";
    public const string PasswordChanged = "password_changed";
    public const string MfaChanged = "mfa_changed";
    public const string AccountDisabled = "account_disabled";
    public const string TokenReuse = "refresh_token_reuse";
}

/// <summary>
/// One sign-in on one device. It lives until the user signs out, stays idle past the idle
/// timeout (NFR-SEC-03), or reaches its maximum lifetime. Each refresh replaces the refresh
/// token; presenting a replaced token again is treated as theft and ends the session.
/// </summary>
public sealed class UserSession
{
    public const int UserAgentMaxLength = 400;
    public const int IpAddressMaxLength = 45;

    private readonly List<RefreshToken> _refreshTokens = [];

    private UserSession()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public ClientType ClientType { get; private set; }

    /// <summary>Space-separated authentication methods used at sign-in, for example "pwd otp".</summary>
    public string AuthenticationMethods { get; private set; } = string.Empty;

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset LastActivityAt { get; private set; }

    public DateTimeOffset IdleExpiresAt { get; private set; }

    public DateTimeOffset AbsoluteExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedReason { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens;

    public static UserSession Start(
        Guid userId,
        ClientType clientType,
        IEnumerable<string> authenticationMethods,
        string refreshTokenHash,
        string? ipAddress,
        string? userAgent,
        DateTimeOffset now,
        TimeSpan idleTimeout,
        TimeSpan maximumLifetime)
    {
        var session = new UserSession
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            ClientType = clientType,
            AuthenticationMethods = string.Join(' ', authenticationMethods),
            IpAddress = Truncate(ipAddress, IpAddressMaxLength),
            UserAgent = Truncate(userAgent, UserAgentMaxLength),
            CreatedAt = now,
            AbsoluteExpiresAt = now + maximumLifetime,
        };
        session.IssueToken(refreshTokenHash, now, idleTimeout);
        return session;
    }

    public bool IsActive(DateTimeOffset now) =>
        RevokedAt is null && now < IdleExpiresAt && now < AbsoluteExpiresAt;

    /// <summary>
    /// Exchanges <paramref name="presented"/> for a new refresh token.
    /// A token replayed within <paramref name="reuseGrace"/> is accepted, so two requests that
    /// refresh at the same moment do not end the session.
    /// </summary>
    public RefreshOutcome Rotate(
        RefreshToken presented,
        string newTokenHash,
        DateTimeOffset now,
        TimeSpan idleTimeout,
        TimeSpan reuseGrace)
    {
        ArgumentNullException.ThrowIfNull(presented);
        if (presented.SessionId != Id)
        {
            throw new InvalidOperationException("The refresh token belongs to another session.");
        }

        if (!IsActive(now))
        {
            return RefreshOutcome.SessionEnded;
        }

        if (presented.ConsumedAt is { } consumedAt && now - consumedAt > reuseGrace)
        {
            Revoke(SessionRevocationReasons.TokenReuse, now);
            return RefreshOutcome.ReuseDetected;
        }

        presented.Consume(now);
        IssueToken(newTokenHash, now, idleTimeout);
        return RefreshOutcome.Rotated;
    }

    public void Revoke(string reason, DateTimeOffset now)
    {
        if (RevokedAt is null)
        {
            RevokedAt = now;
            RevokedReason = reason;
        }
    }

    private void IssueToken(string tokenHash, DateTimeOffset now, TimeSpan idleTimeout)
    {
        var idleExpiry = now + idleTimeout;
        IdleExpiresAt = idleExpiry < AbsoluteExpiresAt ? idleExpiry : AbsoluteExpiresAt;
        LastActivityAt = now;
        _refreshTokens.Add(new RefreshToken(Id, tokenHash, now, IdleExpiresAt));
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is { Length: > 0 } && value.Length > maxLength ? value[..maxLength] : value;
}

/// <summary>A single-use token that renews a session. Only its hash is stored.</summary>
public sealed class RefreshToken
{
    public const int TokenHashLength = 64;

    private RefreshToken()
    {
    }

    internal RefreshToken(Guid sessionId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt)
    {
        Id = Guid.CreateVersion7(now);
        SessionId = sessionId;
        TokenHash = tokenHash;
        CreatedAt = now;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; private set; }

    public Guid SessionId { get; private set; }

    public UserSession Session { get; private set; } = null!;

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    internal void Consume(DateTimeOffset now) => ConsumedAt ??= now;
}
