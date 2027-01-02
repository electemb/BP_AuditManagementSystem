using Crm.Identity.Contracts;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Security;

namespace Crm.Scheduling.Application;

/// <summary>What one reader may do in allocation. Worked out once for a request.</summary>
public sealed record SchedulingRights(bool Read, bool SetDates, bool SeeSemiAnnounced, bool SeeUnannounced, bool Allocate, bool UpdateOffers)
{
    /// <summary>
    /// The one place that decides who may see the exact day of an audit (SRS FR-SCH-03, FR-SCH-04).
    /// An announced date is open to everyone who can see the audit, and so is every date once the auditor has arrived.
    /// </summary>
    public bool SeesDateOf(Audit audit) => audit.DateIsOpen || audit.Communication switch
    {
        CommunicationType.SemiAnnounced => SeeSemiAnnounced,
        CommunicationType.Unannounced => SeeUnannounced,
        _ => true,
    };

    /// <summary>A secret date can only be set by someone who is allowed to know it.</summary>
    public bool MaySet(CommunicationType communication) => SetDates && communication switch
    {
        CommunicationType.SemiAnnounced => SeeSemiAnnounced,
        CommunicationType.Unannounced => SeeUnannounced,
        _ => true,
    };

    public AllocationRights ToContract() => new(SetDates, SetDates && SeeSemiAnnounced && SeeUnannounced, Allocate, UpdateOffers);
}

/// <summary>Whose portal records an office user may see: none, only those of released reports, or all.</summary>
public enum PortalView
{
    None,
    AfterRelease,
    Always,
}

public static class PortalViewExtensions
{
    public static bool Sees(this PortalView view, Audit audit) => view == PortalView.Always || (view == PortalView.AfterRelease && audit.IsReleased);
}

/// <summary>What the signed-in user may do with scheduling and offers, and the business date.</summary>
public sealed class SchedulingAccess(ICurrentUser currentUser, IPermissionService permissions, TimeProvider clock)
{
    /// <summary>The business runs on India time, which has no daylight saving.</summary>
    public static readonly TimeSpan BusinessOffset = new(5, 30, 0);

    public Guid UserId => currentUser.UserId ?? throw new InvalidOperationException("No user is signed in.");

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(Now.ToOffset(BusinessOffset).DateTime);

    /// <summary>The day of a moment where the business is.</summary>
    public static DateOnly DayOf(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(BusinessOffset).DateTime);

    /// <summary>A moment given as a date and a time of day where the business is.</summary>
    public static DateTimeOffset At(DateOnly day, TimeOnly time) => new DateTimeOffset(day.ToDateTime(time), BusinessOffset).ToUniversalTime();

    /// <summary>
    /// Whether the user holds the permission for every audit. Auditors hold these permissions
    /// for their own audits only, which counts for nothing here until auditors have accounts.
    /// </summary>
    public async ValueTask<bool> MayAsync(string permission, CancellationToken cancellationToken) =>
        await permissions.GetScopeAsync(currentUser.Roles, permission, cancellationToken) == PermissionScope.All;

    /// <summary>
    /// Sales may see where an audit stands on the portal only after the report is released (SRS section 2.3).
    /// Those who work on it before that also read the internal review.
    /// </summary>
    public async ValueTask<PortalView> PortalViewAsync(CancellationToken cancellationToken) =>
        !await MayAsync(Permissions.Portal.Read, cancellationToken) ? PortalView.None
        : await MayAsync(Permissions.Review.Read, cancellationToken) || await MayAsync(Permissions.Portal.Update, cancellationToken) ? PortalView.Always
        : PortalView.AfterRelease;

    public async ValueTask<SchedulingRights> RightsAsync(CancellationToken cancellationToken) => new(
        await MayAsync(Permissions.Offers.Read, cancellationToken),
        await MayAsync(Permissions.Scheduling.Update, cancellationToken),
        await MayAsync(Permissions.Scheduling.ReadSemiAnnouncedDate, cancellationToken),
        await MayAsync(Permissions.Scheduling.ReadUnannouncedDate, cancellationToken),
        await MayAsync(Permissions.Offers.Create, cancellationToken),
        await MayAsync(Permissions.Offers.Update, cancellationToken));
}
