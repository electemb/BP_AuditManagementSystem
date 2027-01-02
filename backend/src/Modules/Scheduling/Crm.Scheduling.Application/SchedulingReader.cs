using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Portals.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;

namespace Crm.Scheduling.Application;

/// <summary>The names an audit is shown with, looked up once for a request.</summary>
public sealed class AuditNames(
    IReadOnlyDictionary<Guid, AuditSite> sites, IReadOnlyDictionary<string, SchemeSummary> schemes, IReadOnlyDictionary<Guid, (string Name, bool External, string Employment)> auditors)
{
    public AuditSite? Site(Audit audit) => sites.GetValueOrDefault(audit.FacilityId);

    public string Facility(Audit audit) => Site(audit)?.FacilityName ?? "Facility removed";

    public string Company(Audit audit) => Site(audit)?.CompanyName ?? "Company removed";

    public string Scheme(Audit audit) => SchemeOf(audit)?.Name ?? audit.SchemeCode;

    public SchemeSummary? SchemeOf(Audit audit) => schemes.GetValueOrDefault(audit.SchemeCode);

    /// <summary>Whether the scheme asks for an internal review before portal submission.</summary>
    public bool ReviewNeeded(Audit audit) => SchemeOf(audit)?.ReviewRequired ?? true;

    public (string Name, bool External, string Employment) Auditor(Guid id) =>
        auditors.GetValueOrDefault(id, ("Auditor removed", false, string.Empty));
}

/// <summary>Shared reading and mapping for allocation and offers.</summary>
public sealed class SchedulingReader(ISchedulingFeed feed, ISchemeDirectory schemes, IAuditorRoster roster, IAllocationSettingsRepository settings)
{
    public async Task<AuditNames> NamesAsync(IReadOnlyCollection<Audit> audits, IReadOnlyCollection<Guid> auditorIds, CancellationToken cancellationToken) => new(
        await feed.GetSitesAsync([.. audits.Select(a => a.FacilityId).Distinct()], cancellationToken),
        (await schemes.ListAsync(cancellationToken)).ToDictionary(s => s.Code),
        auditorIds.Count == 0
            ? new Dictionary<Guid, (string, bool, string)>()
            : await roster.GetNamesAsync([.. auditorIds.Distinct()], cancellationToken));

    public async Task<AllocationSettings> SettingsAsync(CancellationToken cancellationToken) =>
        await settings.FindAsync(cancellationToken) ?? AllocationSettings.Default();

    /// <summary>The dates of an audit, with the exact day left out for a reader who may not know it.</summary>
    public static AuditDateView DateView(Audit audit, SchedulingRights rights)
    {
        if (!audit.HasDate || audit.Schedule is not { } schedule)
        {
            return new AuditDateView(false, false, null, null, null, null);
        }

        var sees = rights.SeesDateOf(audit);

        // The range of a semi-announced audit is what the client is told, so anyone may see it.
        var window = sees || audit.Communication == CommunicationType.SemiAnnounced;
        return new AuditDateView(
            true,
            !sees,
            sees ? schedule.FirstDay : null,
            sees ? audit.LastDayFrom(schedule.FirstDay) : null,
            window ? audit.WindowFrom : null,
            window ? audit.WindowTo : null);
    }

    /// <summary>The dates as they are, for a form that changes them. Null when there are none, or the reader may not know the exact day.</summary>
    public static AuditDatesResponse? EditView(Audit audit, SchedulingRights rights) =>
        audit is { HasDate: true, Schedule: { } schedule, Communication: { } communication } && rights.SeesDateOf(audit)
            ? new AuditDatesResponse(communication.ToString(), audit.WindowFrom, audit.WindowTo, schedule.FirstDay, audit.ClientConfirmed)
            : null;

    public async Task<IReadOnlyList<AuditListItem>> ToItemsAsync(
        IReadOnlyCollection<Audit> audits, SchedulingRights rights, CancellationToken cancellationToken)
    {
        var names = await NamesAsync(audits, [.. audits.Where(a => a.AuditorId.HasValue).Select(a => a.AuditorId!.Value)], cancellationToken);
        return
        [
            .. audits.Select(a => new AuditListItem(
                a.Id, a.Number, names.Company(a), names.Facility(a), names.Scheme(a), a.Communication?.ToString(), DateView(a, rights),
                a.AuditorId, a.AuditorId is { } id ? names.Auditor(id).Name : null, a.ManDays, a.Status.ToString(),
                SchedulingAccess.DayOf(a.CreatedAt))),
        ];
    }

    public static OfferLine ToLine(Offer offer, Audit audit, AuditNames names)
    {
        var (auditorName, external, employment) = names.Auditor(offer.AuditorId);
        return new OfferLine(
            offer.Id, offer.Number, audit.Id, audit.Number, names.Company(audit), names.Facility(audit), names.Scheme(audit),
            offer.AuditorId, auditorName, external ? "External" : "Internal", employment, offer.SentOn, offer.ExpiresAt, offer.Fee, Offer.Currency,
            offer.SentBy, offer.Status.ToString(), offer.Reason, audit.Status == AuditStatus.ReadyToSchedule);
    }
}
