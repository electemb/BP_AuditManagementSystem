using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.Scheduling.Application;

/// <summary>
/// Visits as the office sees them, and one audit with its visit and claims for anyone who may
/// open it (SRS FR-VIS-01 to 04). Operations can confirm an arrival or the end of fieldwork
/// for an auditor who had no signal.
/// </summary>
public sealed class VisitService(
    IAuditRepository audits,
    IVisitRepository visits,
    IExpenseRepository expenses,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    VisitReader visitReader,
    SchedulingAccess access,
    IAuditorRoster roster,
    IUserLookup users,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";

    public async Task<Result<VisitListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Visits.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var rights = await access.RightsAsync(cancellationToken);
        var radius = await visitReader.RadiusAsync(cancellationToken);
        var byAudit = (await visits.ListAsync(cancellationToken)).ToDictionary(v => v.AuditId);
        var rows = (await audits.ListAsync(null, cancellationToken))
            .Where(a => byAudit.ContainsKey(a.Id) || a.Status == AuditStatus.Scheduled)
            .ToList();
        var names = await reader.NamesAsync(rows, [.. rows.Where(a => a.AuditorId.HasValue).Select(a => a.AuditorId!.Value)], cancellationToken);

        return new VisitListResponse(
            [
                .. rows
                    .Select(a => (Audit: a, Visit: byAudit.GetValueOrDefault(a.Id)))
                    .OrderByDescending(r => r.Visit is not null)
                    .ThenByDescending(r => r.Visit?.CheckInAt)
                    .ThenBy(r => r.Audit.Number)
                    .Select(r => new VisitLine(
                        r.Audit.Id, r.Audit.Number, names.Company(r.Audit), names.Facility(r.Audit),
                        r.Audit.AuditorId, r.Audit.AuditorId is { } auditorId ? names.Auditor(auditorId).Name : string.Empty,
                        SchedulingReader.DateView(r.Audit, rights),
                        r.Visit?.CheckInAt, r.Visit?.CheckOutAt, r.Visit?.DaysOnSite(SchedulingAccess.BusinessOffset), r.Visit?.DistanceMetres,
                        VisitReader.StateOf(r.Visit, radius))),
            ],
            radius,
            await access.MayAsync(Permissions.Visits.Update, cancellationToken));
    }

    /// <summary>One audit with its visit. For the office, and for the auditor who has the audit.</summary>
    public async Task<Result<AuditVisitDetail>> GetAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        var office = await access.MayAsync(Permissions.Visits.Read, cancellationToken);
        var me = office ? null : await roster.FindByUserAsync(access.UserId, cancellationToken);
        var mine = me is not null && found.AuditorId == me.Id;
        if (!office && !mine)
        {
            // Someone else's audit does not exist for an auditor.
            return SchedulingErrors.AuditNotFound;
        }

        var visit = await visits.FindForAuditAsync(auditId, cancellationToken);
        var seesExpenses = mine || await access.MayAsync(Permissions.Expenses.Read, cancellationToken);
        var claims = seesExpenses
            ? (await expenses.ListForAuditAsync(auditId, cancellationToken)).Where(e => !mine || e.AuditorId == me!.Id).ToList()
            : null;
        var names = await reader.NamesAsync(
            [found], [.. (claims ?? []).Select(e => e.AuditorId), .. found.AuditorId is { } a ? [a] : Array.Empty<Guid>()], cancellationToken);
        var radius = await visitReader.RadiusAsync(cancellationToken);
        var site = names.Site(found);
        var confirms = office && await access.MayAsync(Permissions.Visits.Update, cancellationToken);
        var auditorName = found.AuditorId is { } id ? names.Auditor(id).Name : null;

        return new AuditVisitDetail(
            found.Id, found.Number, found.Status.ToString(), names.Facility(found), names.Company(found), names.Scheme(found),
            site?.Address, site?.Latitude, site?.Longitude, found.ManDays, found.Communication?.ToString(),
            SchedulingReader.DateView(found, mine ? VisitReader.OwnAudit : await access.RightsAsync(cancellationToken)),
            auditorName,
            visit is null ? null : await ToViewAsync(visit, auditorName, radius, cancellationToken),
            claims is null ? null : [.. claims.Select(e => VisitReader.ToLine(e, found, names))],
            radius,
            access.Today,
            new AuditVisitRights(
                confirms && visit is null && found.Status == AuditStatus.Scheduled,
                confirms && found.Status == AuditStatus.InProgress,
                office && await access.MayAsync(Permissions.Expenses.Approve, cancellationToken),
                mine,
                mine && found.Status == AuditStatus.Scheduled && found.Schedule?.FirstDay <= access.Today,
                mine && found.Status == AuditStatus.InProgress,
                mine && visit is not null && found.Status != AuditStatus.Closed));
    }

    /// <summary>Records an arrival for an auditor who could not check in from a phone. The audit date becomes the arrival date.</summary>
    public async Task<Result<AuditVisitDetail>> ConfirmAsync(Guid auditId, ManualVisitRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Visits.Update, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        var day = request.Date!.Value;
        var arrivedAt = SchedulingAccess.At(day, TimeOnly.ParseExact(request.Time!, "HH:mm"));
        if (day > access.Today)
        {
            return SchedulingErrors.Field("visits.future", "date", "Choose today or an earlier date.");
        }

        if (arrivedAt > access.Now)
        {
            return SchedulingErrors.Field("visits.future", "time", "Choose a time that has passed.");
        }

        if (found.AuditorId is not { } auditorId || !found.ArriveOn(day, access.UserId, access.Now, out var change))
        {
            return SchedulingErrors.NotDue;
        }

        if (change is not null)
        {
            audits.Add(change);
        }

        var reason = request.Reason!.Trim();
        visits.Add(Visit.ConfirmedByOffice(found.Id, auditorId, arrivedAt, reason, access.UserId, access.Now));
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.NotDue;
        }

        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, "Visit confirmed manually.", reason), cancellationToken);
        return await GetAsync(auditId, cancellationToken);
    }

    /// <summary>Ends the visit for an auditor who could not check out.</summary>
    public async Task<Result<AuditVisitDetail>> ConfirmFieldworkAsync(Guid auditId, ReasonRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Visits.Update, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        var reason = request.Reason!.Trim();
        if (await visits.FindForAuditAsync(auditId, cancellationToken) is not { } visit
            || found.Status != AuditStatus.InProgress
            || !visit.CheckOutByOffice(reason, access.UserId, access.Now))
        {
            return SchedulingErrors.NotOnSite;
        }

        found.FinishFieldwork(access.Now, reason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, "Fieldwork confirmed for the auditor.", reason), cancellationToken);
        return await GetAsync(auditId, cancellationToken);
    }

    private async Task<VisitView> ToViewAsync(Visit visit, string? auditorName, int radius, CancellationToken cancellationToken)
    {
        // The office acts under its own name. The auditor's own check-in and check-out carry the auditor's name.
        Guid[] officeIds = [.. new[] { visit.Manual ? visit.RecordedBy : (Guid?)null, visit.CheckOutReason is null ? null : visit.CheckOutBy }.OfType<Guid>()];
        var people = officeIds.Length == 0 ? new Dictionary<Guid, string>() : await users.GetNamesAsync(officeIds, cancellationToken);
        return new VisitView(
            visit.CheckInAt, visit.CheckOutAt,
            visit.Manual ? people.GetValueOrDefault(visit.RecordedBy, "Someone who has left") : auditorName ?? "Auditor removed",
            visit.Manual, visit.ManualReason, visit.DistanceMetres, visit.IsOutside(radius),
            visit is { CheckOutReason: not null, CheckOutBy: { } by } ? people.GetValueOrDefault(by, "Someone who has left") : null,
            visit.CheckOutReason);
    }
}
