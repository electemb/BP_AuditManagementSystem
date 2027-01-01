using Crm.Identity.Contracts;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application;

/// <summary>What the signed-in user may do with client records, and the business date.</summary>
public sealed class ClientAccess(ICurrentUser currentUser, IPermissionService permissions, TimeProvider clock)
{
    /// <summary>The business runs on India time, which has no daylight saving.</summary>
    private static readonly TimeSpan BusinessOffset = new(5, 30, 0);

    public Guid UserId => currentUser.UserId ?? throw new InvalidOperationException("No user is signed in.");

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(Now.ToOffset(BusinessOffset).DateTime);

    public ValueTask<PermissionScope?> ScopeAsync(string permission, CancellationToken cancellationToken) =>
        permissions.GetScopeAsync(currentUser.Roles, permission, cancellationToken);

    /// <summary>Personal data shows in full to those who may see all of it, and to the record's owner.</summary>
    public async ValueTask<bool> CanUnmaskAsync(Guid? ownerId, CancellationToken cancellationToken) =>
        await ScopeAsync(Permissions.Enrollment.ViewUnmasked, cancellationToken) switch
        {
            PermissionScope.All => true,
            PermissionScope.Own => ownerId is not null && ownerId == currentUser.UserId,
            _ => false,
        };

    /// <summary>
    /// How much of the client research the user may see. Those limited to their own audits
    /// see none yet, because audits are not assigned to anyone until scheduling exists.
    /// </summary>
    public async ValueTask<ResearchView> ResearchViewAsync(CancellationToken cancellationToken)
    {
        if (await ScopeAsync(Permissions.Research.Read, cancellationToken) == PermissionScope.All)
        {
            return ResearchView.Findings;
        }

        return await ScopeAsync(Permissions.Research.ReadResult, cancellationToken) is null ? ResearchView.None : ResearchView.ResultOnly;
    }

    /// <summary>KYC documents open for those who verify them, and for anyone who may unmask the company's data.</summary>
    public async ValueTask<bool> CanOpenKycAsync(Guid? ownerId, CancellationToken cancellationToken) =>
        await ScopeAsync(Permissions.Enrollment.VerifyKyc, cancellationToken) is not null
        || await CanUnmaskAsync(ownerId, cancellationToken);
}

public enum ResearchView
{
    None = 0,

    /// <summary>Sales: the Go / No-go result, not the findings.</summary>
    ResultOnly = 1,
    Findings = 2,
}
