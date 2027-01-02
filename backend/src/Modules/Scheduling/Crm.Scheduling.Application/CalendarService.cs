using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>Audit days and leave, for the calendar by month and by auditor.</summary>
public sealed class CalendarService(
    IAuditRepository audits, AuditIntake intake, SchedulingReader reader, SchedulingAccess access, IAuditorRoster roster)
{
    public async Task<Result<CalendarResponse>> GetAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Scheduling.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var rights = await access.RightsAsync(cancellationToken);
        await intake.RefreshAsync(cancellationToken);
        var planned = (await audits.ListAsync(null, cancellationToken)).Where(a => a.HasDate && a.Status != AuditStatus.Cancelled).ToList();
        return new CalendarResponse(
            access.Today,
            await reader.ToItemsAsync(planned, rights, cancellationToken),
            [
                .. (await roster.ListAsync(cancellationToken)).Where(a => a.Active).Select(a => new CalendarAuditor(
                    a.Id, a.FullName, a.Employment, [.. a.Leave.Select(l => new CalendarPeriod(l.From, l.To))], BusyFor(a.Id, planned, rights))),
            ]);
    }

    /// <summary>
    /// The list of audits names the auditor of each one, so marking the exact days here would give a
    /// sealed date away. Only the range the client was told is marked, and nothing for an unannounced audit.
    /// </summary>
    public static IReadOnlyList<CalendarPeriod> BusyFor(Guid auditorId, IEnumerable<Audit> planned, SchedulingRights rights) =>
    [
        .. planned
            .Where(a => a.AuditorId == auditorId && !rights.SeesDateOf(a))
            .Select(a => SchedulingReader.DateView(a, rights))
            .Where(d => d is { WindowFrom: not null, WindowTo: not null })
            .Select(d => new CalendarPeriod(d.WindowFrom!.Value, d.WindowTo!.Value)),
    ];
}
