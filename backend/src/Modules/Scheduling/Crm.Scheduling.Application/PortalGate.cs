using Crm.Auditors.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>The one place that decides who may open the portal record and the findings of an audit.</summary>
public sealed class PortalGate(IAuditRepository audits, IAuditorRoster roster, SchedulingAccess access)
{
    /// <returns>The audit, tracked, and whether the signed-in user is its auditor.</returns>
    public async Task<Result<(Audit Audit, bool Mine)>> OpenAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        // Someone in the office can be an auditor as well, so this is asked of everyone.
        if (found.AuditorId is { } auditorId && (await roster.FindByUserAsync(access.UserId, cancellationToken))?.Id == auditorId)
        {
            return (found, true);
        }

        var view = await access.PortalViewAsync(cancellationToken);
        if (view.Sees(found))
        {
            return (found, false);
        }

        // Someone else's audit does not exist for an auditor.
        return view == PortalView.None ? SchedulingErrors.AuditNotFound : SchedulingErrors.NotReleased;
    }
}
