using Crm.Identity.Application.Abstractions;
using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Crm.Identity.Application.Authentication;

/// <summary>Starts, renews and ends sign-in sessions.</summary>
public sealed class SessionService(
    ISessionRepository sessions,
    ISecurityPolicyRepository policies,
    ITokenService tokens,
    ISecretGenerator secrets,
    ISessionValidator validator,
    ISecurityEventLog events,
    UserManager<User> users,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    IOptions<IdentityModuleOptions> options)
{
    /// <summary>
    /// Creates a session and its first tokens. Does not save: the caller commits it together
    /// with the rest of the sign-in.
    /// </summary>
    public async Task<TokenPair> StartAsync(
        User user,
        IList<string> roles,
        ClientContext client,
        IEnumerable<string> authenticationMethods,
        CancellationToken cancellationToken)
    {
        var policy = await policies.GetAsync(cancellationToken);
        var secret = secrets.Generate();
        var session = UserSession.Start(
            user.Id,
            client.ClientType,
            authenticationMethods,
            secret.Hash,
            client.IpAddress,
            client.UserAgent,
            clock.GetUtcNow(),
            policy.SessionIdleTimeout,
            policy.SessionLifetime);

        sessions.Add(session);
        return CreateTokens(user, roles, session, secret.Value);
    }

    public async Task<Result<TokenPair>> RefreshAsync(
        string refreshToken, ClientContext client, CancellationToken cancellationToken)
    {
        var presented = await sessions.FindRefreshTokenAsync(secrets.Hash(refreshToken), cancellationToken);
        if (presented is null)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var session = presented.Session;
        var now = clock.GetUtcNow();
        var user = await users.FindByIdAsync(session.UserId.ToString());
        if (user is null || !user.CanSignIn)
        {
            await EndAsync(session, SessionRevocationReasons.AccountDisabled, cancellationToken);
            return IdentityErrors.InvalidRefreshToken;
        }

        var policy = await policies.GetAsync(cancellationToken);
        var secret = secrets.Generate();
        var outcome = session.Rotate(
            presented,
            secret.Hash,
            now,
            policy.SessionIdleTimeout,
            TimeSpan.FromSeconds(options.Value.RefreshReuseGraceSeconds));

        switch (outcome)
        {
            case RefreshOutcome.Rotated:
                await unitOfWork.SaveChangesAsync(cancellationToken);
                var roles = await users.GetRolesAsync(user);
                return CreateTokens(user, roles, session, secret.Value);

            case RefreshOutcome.ReuseDetected:
                events.Record(SecurityEventType.RefreshTokenReuse, user.Id, client, detail: $"session {session.Id}");
                validator.Invalidate(session.Id);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return IdentityErrors.InvalidRefreshToken;

            default:
                return IdentityErrors.InvalidRefreshToken;
        }
    }

    /// <summary>Signs out the session the refresh token belongs to. Succeeds even when the token is unknown.</summary>
    public async Task SignOutAsync(string refreshToken, ClientContext client, CancellationToken cancellationToken)
    {
        var presented = await sessions.FindRefreshTokenAsync(secrets.Hash(refreshToken), cancellationToken);
        if (presented is null || presented.Session.RevokedAt is not null)
        {
            return;
        }

        events.Record(SecurityEventType.SignedOut, presented.Session.UserId, client);
        await EndAsync(presented.Session, SessionRevocationReasons.SignedOut, cancellationToken);
    }

    public async Task<IReadOnlyList<SessionResponse>> ListAsync(
        Guid userId, Guid? currentSessionId, CancellationToken cancellationToken)
    {
        var active = await sessions.ListActiveAsync(userId, clock.GetUtcNow(), cancellationToken);
        return
        [
            .. active.Select(s => new SessionResponse(
                s.Id,
                s.ClientType.ToString(),
                s.IpAddress,
                s.UserAgent,
                s.CreatedAt,
                s.LastActivityAt,
                s.IdleExpiresAt,
                s.Id == currentSessionId)),
        ];
    }

    public async Task<Result> RevokeAsync(
        Guid userId, Guid sessionId, ClientContext client, CancellationToken cancellationToken)
    {
        var session = await sessions.FindAsync(sessionId, userId, cancellationToken);
        if (session is null || !session.IsActive(clock.GetUtcNow()))
        {
            return IdentityErrors.SessionNotFound;
        }

        events.Record(SecurityEventType.SessionRevoked, userId, client, detail: $"session {session.Id}");
        await EndAsync(session, SessionRevocationReasons.RevokedByUser, cancellationToken);
        return Result.Success();
    }

    /// <summary>
    /// Ends every active session of the user, optionally keeping one. Does not save: the
    /// caller commits it with the change that made it necessary.
    /// </summary>
    public async Task RevokeAllAsync(
        Guid userId, string reason, Guid? exceptSessionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        foreach (var session in await sessions.ListActiveAsync(userId, now, cancellationToken))
        {
            if (session.Id == exceptSessionId)
            {
                continue;
            }

            session.Revoke(reason, now);
            validator.Invalidate(session.Id);
        }
    }

    private async Task EndAsync(UserSession session, string reason, CancellationToken cancellationToken)
    {
        session.Revoke(reason, clock.GetUtcNow());
        validator.Invalidate(session.Id);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private TokenPair CreateTokens(User user, IEnumerable<string> roles, UserSession session, string refreshToken)
    {
        var accessToken = tokens.CreateAccessToken(user, roles, session);
        return new TokenPair(
            accessToken.Value,
            accessToken.ExpiresAt,
            refreshToken,
            session.IdleExpiresAt,
            session.AbsoluteExpiresAt);
    }
}
