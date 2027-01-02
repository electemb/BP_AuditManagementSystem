using Crm.Identity.Domain.Sessions;

namespace Crm.Identity.UnitTests;

public class UserSessionTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Idle = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(20);

    private static UserSession NewSession() => UserSession.Start(
        Guid.NewGuid(), ClientType.Web, ["pwd", "otp"], "hash-1", "203.0.113.7", "Chrome", Start, Idle, Lifetime);

    [Fact]
    public void A_new_session_is_active_until_the_idle_timeout()
    {
        var session = NewSession();

        Assert.True(session.IsActive(Start.AddMinutes(29)));
        Assert.False(session.IsActive(Start.AddMinutes(30)));
        Assert.Equal("pwd otp", session.AuthenticationMethods);
    }

    [Fact]
    public void Refreshing_replaces_the_token_and_slides_the_idle_timeout()
    {
        var session = NewSession();
        var first = session.RefreshTokens.Single();

        var outcome = session.Rotate(first, "hash-2", Start.AddMinutes(20), Idle, Grace);

        Assert.Equal(RefreshOutcome.Rotated, outcome);
        Assert.NotNull(first.ConsumedAt);
        Assert.Equal(2, session.RefreshTokens.Count);
        Assert.True(session.IsActive(Start.AddMinutes(49)));
        Assert.False(session.IsActive(Start.AddMinutes(50)));
    }

    [Fact]
    public void A_replayed_token_after_the_grace_period_revokes_the_session()
    {
        var session = NewSession();
        var first = session.RefreshTokens.Single();
        session.Rotate(first, "hash-2", Start.AddMinutes(1), Idle, Grace);

        var outcome = session.Rotate(first, "hash-3", Start.AddMinutes(2), Idle, Grace);

        Assert.Equal(RefreshOutcome.ReuseDetected, outcome);
        Assert.False(session.IsActive(Start.AddMinutes(2)));
        Assert.Equal(SessionRevocationReasons.TokenReuse, session.RevokedReason);
    }

    [Fact]
    public void A_replayed_token_within_the_grace_period_is_accepted()
    {
        var session = NewSession();
        var first = session.RefreshTokens.Single();
        session.Rotate(first, "hash-2", Start.AddMinutes(1), Idle, Grace);

        var outcome = session.Rotate(first, "hash-3", Start.AddMinutes(1).AddSeconds(5), Idle, Grace);

        Assert.Equal(RefreshOutcome.Rotated, outcome);
        Assert.True(session.IsActive(Start.AddMinutes(2)));
    }

    [Fact]
    public void A_session_cannot_be_refreshed_after_it_goes_idle()
    {
        var session = NewSession();

        var outcome = session.Rotate(session.RefreshTokens.Single(), "hash-2", Start.AddMinutes(31), Idle, Grace);

        Assert.Equal(RefreshOutcome.SessionEnded, outcome);
    }

    [Fact]
    public void Activity_never_extends_a_session_past_its_maximum_lifetime()
    {
        var session = NewSession();
        var now = Start;
        var token = session.RefreshTokens.Single();
        var number = 1;

        while (now < Start + Lifetime - Idle)
        {
            now = now.AddMinutes(25);
            Assert.Equal(RefreshOutcome.Rotated, session.Rotate(token, $"hash-{++number}", now, Idle, Grace));
            token = session.RefreshTokens.Last();
        }

        Assert.True(session.IdleExpiresAt <= session.AbsoluteExpiresAt);
        Assert.False(session.IsActive(Start + Lifetime));
    }

    [Fact]
    public void A_revoked_session_is_not_active_and_keeps_its_first_reason()
    {
        var session = NewSession();

        session.Revoke(SessionRevocationReasons.SignedOut, Start.AddMinutes(1));
        session.Revoke(SessionRevocationReasons.RevokedByAdmin, Start.AddMinutes(2));

        Assert.False(session.IsActive(Start.AddMinutes(1)));
        Assert.Equal(SessionRevocationReasons.SignedOut, session.RevokedReason);
    }
}
