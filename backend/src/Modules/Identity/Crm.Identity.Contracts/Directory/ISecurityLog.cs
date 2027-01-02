namespace Crm.Identity.Contracts.Directory;

/// <param name="Type">For example SignInSucceeded or PasswordChanged.</param>
/// <param name="UserId">The account it is about. Null when a sign-in named an unknown email.</param>
/// <param name="ActorId">Who did it, when that was someone else.</param>
public sealed record SecurityLogLine(Guid Id, DateTimeOffset OccurredAt, string Type, Guid? UserId, Guid? ActorId, string? Email, string? IpAddress, string? Detail);

/// <summary>Sign-ins and changes to accounts, for the audit log screen.</summary>
public interface ISecurityLog
{
    /// <summary>Events in the period, newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<SecurityLogLine>> ListAsync(DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken cancellationToken);
}
