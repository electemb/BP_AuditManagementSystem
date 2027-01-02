using Crm.Auditors.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>
/// An auditor's own check-in and check-out, from a phone at the facility (SRS FR-VIS-01, 02).
/// A check-in away from the facility pin is kept and flagged, never refused.
/// </summary>
public sealed class MyVisitService(
    IAuditRepository audits,
    IVisitRepository visits,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    VisitReader visitReader,
    SchedulingAccess access,
    IAuditorRoster roster,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";

    public async Task<Result<MyVisitsResponse>> GetAsync(CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { } me)
        {
            return SchedulingErrors.NotAnAuditor;
        }

        var radius = await visitReader.RadiusAsync(cancellationToken);
        var mine = (await audits.ListForAuditorAsync(me.Id, cancellationToken)).Where(a => a.Schedule is not null).ToList();
        var byAudit = (await visits.ListForAuditorAsync(me.Id, cancellationToken)).ToDictionary(v => v.AuditId);
        var names = await reader.NamesAsync(mine, [], cancellationToken);

        MyVisitLine Line(Audit a)
        {
            var visit = byAudit.GetValueOrDefault(a.Id);
            var site = names.Site(a);
            return new MyVisitLine(
                a.Id, a.Number, names.Facility(a), names.Company(a), site?.Latitude, site?.Longitude, a.Schedule!.FirstDay,
                visit?.CheckInAt, visit?.CheckOutAt, VisitReader.StateOf(visit, radius));
        }

        var waiting = mine.Where(a => a.Status == AuditStatus.Scheduled).OrderBy(a => a.Schedule!.FirstDay).ToList();
        return new MyVisitsResponse(
            [.. mine.Where(a => a.Status == AuditStatus.InProgress).Select(Line)],
            [.. waiting.Where(a => a.Schedule!.FirstDay <= access.Today).Select(Line)],
            waiting.FirstOrDefault(a => a.Schedule!.FirstDay > access.Today) is { } next ? Line(next) : null,
            [
                .. mine.Where(a => byAudit.ContainsKey(a.Id) && a.Status != AuditStatus.InProgress)
                    .OrderByDescending(a => byAudit[a.Id].CheckInAt).Select(Line),
            ],
            radius,
            access.Today);
    }

    public async Task<Result<MyVisitLine>> CheckInAsync(Guid auditId, PositionRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (found, me) = loaded.Value;
        if (found.Status != AuditStatus.Scheduled || found.Schedule is not { } schedule)
        {
            return SchedulingErrors.NotDue;
        }

        if (schedule.FirstDay > access.Today)
        {
            return SchedulingErrors.TooEarly;
        }

        var names = await reader.NamesAsync([found], [], cancellationToken);
        var position = VisitReader.Measure(names.Site(found), request);
        var visit = Visit.ByPhone(found.Id, me.Id, position, access.UserId, access.Now);
        found.Arrive(access.Now);
        visits.Add(visit);
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.NotDue;
        }

        var radius = await visitReader.RadiusAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Create", EntityType, found.Number, found.Id,
                position.DistanceMetres is { } metres
                    ? $"Checked in by {me.FullName}, {metres} m from the facility pin{(visit.IsOutside(radius) ? $", outside {radius} m" : string.Empty)}."
                    : $"Checked in by {me.FullName}. The facility has no pin to measure from."),
            cancellationToken);
        return ToLine(found, visit, names, radius);
    }

    /// <summary>The auditor leaves the facility, which ends fieldwork.</summary>
    public async Task<Result<MyVisitLine>> CheckOutAsync(Guid auditId, PositionRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (found, me) = loaded.Value;
        var names = await reader.NamesAsync([found], [], cancellationToken);
        if (found.Status != AuditStatus.InProgress
            || await visits.FindForAuditAsync(auditId, cancellationToken) is not { } visit
            || !visit.CheckOut(VisitReader.Measure(names.Site(found), request), access.UserId, access.Now))
        {
            return SchedulingErrors.NotOnSite;
        }

        found.FinishFieldwork(access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, found.Number, found.Id, $"Checked out by {me.FullName}. Fieldwork done."), cancellationToken);
        return ToLine(found, visit, names, await visitReader.RadiusAsync(cancellationToken));
    }

    /// <summary>An audit the signed-in auditor has. Anyone else's audit does not exist for them.</summary>
    private async Task<Result<(Audit Audit, RosterAuditor Me)>> LoadAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { } me)
        {
            return SchedulingErrors.NotAnAuditor;
        }

        return await audits.FindAsync(auditId, cancellationToken) is { } found && found.AuditorId == me.Id
            ? (found, me)
            : SchedulingErrors.AuditNotFound;
    }

    private static MyVisitLine ToLine(Audit found, Visit visit, AuditNames names, int radius)
    {
        var site = names.Site(found);
        return new MyVisitLine(
            found.Id, found.Number, names.Facility(found), names.Company(found), site?.Latitude, site?.Longitude, found.Schedule!.FirstDay,
            visit.CheckInAt, visit.CheckOutAt, VisitReader.StateOf(visit, radius));
    }
}
