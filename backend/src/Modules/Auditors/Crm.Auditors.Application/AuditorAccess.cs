using Crm.Auditors.Domain;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Security;

namespace Crm.Auditors.Application;

/// <summary>What the signed-in user may do with the auditor pool, and the business date.</summary>
public sealed class AuditorAccess(ICurrentUser currentUser, IPermissionService permissions, TimeProvider clock)
{
    /// <summary>The business runs on India time, which has no daylight saving.</summary>
    internal static readonly TimeSpan BusinessOffset = new(5, 30, 0);

    public Guid UserId => currentUser.UserId ?? throw new InvalidOperationException("No user is signed in.");

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(Now.ToOffset(BusinessOffset).DateTime);

    /// <summary>
    /// Whether the user holds the permission for the whole pool. Auditors hold pool permissions
    /// for their own record only: see <see cref="IsOwnAsync"/>.
    /// </summary>
    public async ValueTask<bool> MayAsync(string permission, CancellationToken cancellationToken) =>
        await permissions.GetScopeAsync(currentUser.Roles, permission, cancellationToken) == PermissionScope.All;

    /// <summary>Whether the user holds the permission for their own record only, as auditors do.</summary>
    public async ValueTask<bool> HoldsOwnAsync(string permission, CancellationToken cancellationToken) =>
        await permissions.GetScopeAsync(currentUser.Roles, permission, cancellationToken) == PermissionScope.Own;

    /// <summary>Whether this is the signed-in auditor's own record, and they hold the permission for it.</summary>
    public async ValueTask<bool> IsOwnAsync(Auditor auditor, string permission, CancellationToken cancellationToken) =>
        auditor.UserId is { } userId && userId == currentUser.UserId && await HoldsOwnAsync(permission, cancellationToken);

    public async ValueTask<bool> MayAnyAsync(CancellationToken cancellationToken, params string[] anyOf)
    {
        foreach (var permission in anyOf)
        {
            if (await MayAsync(permission, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    public ValueTask<bool> MayReadAsync(CancellationToken cancellationToken) => MayAsync(Permissions.AuditorPool.Read, cancellationToken);

    public ValueTask<bool> MayCreateAsync(CancellationToken cancellationToken) => MayAsync(Permissions.AuditorPool.Create, cancellationToken);

    public ValueTask<bool> MayUpdateAsync(CancellationToken cancellationToken) => MayAsync(Permissions.AuditorPool.Update, cancellationToken);

    /// <summary>Fees and onboarding papers: those who keep the pool, check KYC or pay auditors.</summary>
    public ValueTask<bool> MaySeeTermsAsync(CancellationToken cancellationToken) => MayAnyAsync(
        cancellationToken, Permissions.AuditorPool.Update, Permissions.AuditorPool.ReadKyc, Permissions.AuditorPool.ReadBankDetails);

    /// <summary>Bank details and the PAN, masked: Operations and Finance.</summary>
    public ValueTask<bool> MaySeeBankAsync(CancellationToken cancellationToken) => MayAnyAsync(
        cancellationToken, Permissions.AuditorPool.ReadKyc, Permissions.AuditorPool.ReadBankDetails);
}
