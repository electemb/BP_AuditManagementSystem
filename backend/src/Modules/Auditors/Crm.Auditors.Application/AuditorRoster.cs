using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;

namespace Crm.Auditors.Application;

/// <summary>What the scheduling module may ask about the auditor pool.</summary>
internal sealed class AuditorRoster(
    IAuditorRepository auditors, IAuditFirmRepository firms, IConductRepository conduct, IAuditorsUnitOfWork unitOfWork, TimeProvider clock) : IAuditorRoster
{
    public async Task<IReadOnlyList<RosterAuditor>> ListAsync(CancellationToken cancellationToken)
    {
        var names = await FirmNamesAsync(cancellationToken);
        var version = (await conduct.CurrentAsync(cancellationToken)).Version;
        return [.. (await auditors.ListFullAsync(cancellationToken)).Where(a => a.Status != AuditorStatus.Ended).Select(a => Map(a, names, version))];
    }

    public async Task<RosterAuditor?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await auditors.FindAsync(id, cancellationToken) is { } auditor
            ? Map(auditor, await FirmNamesAsync(cancellationToken), (await conduct.CurrentAsync(cancellationToken)).Version)
            : null;

    public async Task<RosterAuditor?> FindByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await auditors.FindByUserAsync(userId, cancellationToken) is { } auditor
            ? Map(auditor, await FirmNamesAsync(cancellationToken), (await conduct.CurrentAsync(cancellationToken)).Version)
            : null;

    public async Task DeclareConflictAsync(Guid auditorId, Guid companyId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await auditors.FindAsync(auditorId, cancellationToken) is { } auditor
            && auditor.DeclareConflict(companyId, reason, DateOnly.FromDateTime(now.ToOffset(AuditorAccess.BusinessOffset).DateTime), now))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyDictionary<Guid, (string Name, bool External, string Employment)>> GetNamesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.ToHashSet();
        return (await auditors.ListAsync(cancellationToken)).Where(a => wanted.Contains(a.Id)).ToDictionary(a => a.Id, a => (a.FullName, a.IsExternal, AuditorLists.Label(a.Employment)));
    }

    private async Task<Dictionary<Guid, string>> FirmNamesAsync(CancellationToken cancellationToken) =>
        (await firms.ListAsync(cancellationToken)).ToDictionary(f => f.Id, f => f.Name);

    private static RosterAuditor Map(Auditor auditor, Dictionary<Guid, string> firmNames, string conductVersion) => new(
        auditor.Id,
        auditor.FullName,
        auditor.IsExternal,
        AuditorLists.Label(auditor.Employment),
        auditor.FirmId is { } firmId ? firmNames.GetValueOrDefault(firmId) : null,
        auditor.BaseCity,
        auditor.Latitude,
        auditor.Longitude,
        auditor.Languages,
        conductVersion,
        auditor.HasAccepted(conductVersion),
        auditor.Status == AuditorStatus.Active && auditor.OnboardingComplete,
        auditor.Status switch
        {
            AuditorStatus.Ended => "Engagement ended",
            AuditorStatus.Active when auditor.OnboardingComplete => string.Empty,
            _ => "Onboarding incomplete",
        },
        auditor.IsExternal && auditor.FeeBasis == FeeBasis.PerAudit,
        auditor.Rate,
        [.. auditor.Qualifications.Select(q => new RosterQualification(q.SchemeCode, q.ValidFrom, q.ValidTo))],
        [.. Periods(auditor, AvailabilityKind.Leave)],
        [.. Periods(auditor, AvailabilityKind.Available)],
        [.. auditor.Conflicts.Select(c => new RosterConflict(c.CompanyId, c.Reason))]);

    private static IEnumerable<RosterPeriod> Periods(Auditor auditor, AvailabilityKind kind) =>
        auditor.Availability.Where(p => p.Kind == kind).Select(p => new RosterPeriod(p.From, p.To, p.Label));
}
