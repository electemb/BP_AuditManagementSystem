namespace Crm.Identity.Contracts.Directory;

/// <param name="External">A freelancer or contract auditor. False for an auditor on the payroll.</param>
public sealed record AuditorLogin(string Email, string FullName, bool External);

/// <summary>
/// The sign-in account behind an auditor in the pool. The pool owns the person's details;
/// the account follows them.
/// </summary>
public interface IAuditorLogins
{
    /// <summary>Whether an account other than the given one already uses the email.</summary>
    Task<bool> EmailTakenAsync(string email, Guid? exceptUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the account with the auditor role that matches the engagement. No invitation is
    /// sent: an administrator sends it from the users page.
    /// </summary>
    /// <returns>The new user's id, or null when the email is already in use.</returns>
    Task<Guid?> CreateAsync(AuditorLogin login, Guid actorId, CancellationToken cancellationToken);

    /// <summary>Carries a changed name, email or engagement type over to the account.</summary>
    Task UpdateAsync(Guid userId, AuditorLogin login, Guid actorId, CancellationToken cancellationToken);

    /// <summary>Ends access at once. History is kept.</summary>
    Task EndAsync(Guid userId, Guid actorId, CancellationToken cancellationToken);
}
