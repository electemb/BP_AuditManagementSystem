using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Auditors.Application;

/// <summary>
/// The code of conduct: the version in force, who has accepted it, publishing a new version
/// and an auditor's own acceptance. Auditors without an acceptance get no offers.
/// </summary>
public sealed class ConductService(
    IConductRepository conduct,
    IAuditorRepository auditors,
    IAuditorsUnitOfWork unitOfWork,
    AuditorAccess access,
    IAuditTrail audit)
{
    private const string EntityType = "Code of conduct";

    public async Task<ConductResponse> GetAsync(CancellationToken cancellationToken)
    {
        var current = await conduct.CurrentAsync(cancellationToken);
        var office = await access.MayReadAsync(cancellationToken);
        var mine = office ? null : await auditors.FindByUserAsync(access.UserId, cancellationToken);
        return new ConductResponse(
            current.Version,
            current.InForceFrom,
            [.. current.Sections.Select(s => new ConductSectionLine(s.Heading, s.Text))],
            office ? [.. (await PoolAsync(cancellationToken)).Select(a => Acceptance(a, current)).OrderBy(a => a.AcceptedAt is not null)] : [],
            mine is null ? null : Acceptance(mine, current),
            await access.MayAsync(Permissions.Administration.ManageSettings, cancellationToken),
            await access.MayUpdateAsync(cancellationToken));
    }

    /// <summary>Puts a new version in force. Every auditor must accept again, and offers pause until they do.</summary>
    public async Task<Result<ConductResponse>> PublishAsync(PublishConductRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Administration.ManageSettings, cancellationToken))
        {
            return AuditorsErrors.NotAllowed;
        }

        var version = request.Version!.Trim();
        if (await conduct.VersionExistsAsync(version, cancellationToken))
        {
            return AuditorsErrors.Field("conduct.version_used", nameof(request.Version), "Use a new version number.");
        }

        conduct.Add(CodeOfConduct.Publish(
            version, request.Sections!.Select(s => new ConductSection(s.Heading!, s.Text!)), access.UserId, access.Today, access.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, EntityType, null, $"Version {version} published."), cancellationToken);
        return await GetAsync(cancellationToken);
    }

    /// <summary>
    /// Notes a reminder to everyone who has not accepted. Nothing is delivered until
    /// notifications are built; the audit log keeps the request.
    /// </summary>
    public async Task<Result<ReminderResponse>> RemindAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayUpdateAsync(cancellationToken))
        {
            return AuditorsErrors.NotAllowed;
        }

        var current = await conduct.CurrentAsync(cancellationToken);
        var pending = (await PoolAsync(cancellationToken)).Count(a => !a.HasAccepted(current.Version));
        if (pending > 0)
        {
            await audit.WriteAsync(
                new AuditRecord("Update", EntityType, EntityType, null, $"Reminder queued for {pending} auditor(s) to accept version {current.Version}."),
                cancellationToken);
        }

        return new ReminderResponse(pending);
    }

    /// <summary>The signed-in auditor accepts the version in force, signing with their full name.</summary>
    public async Task<Result<ConductResponse>> AcceptAsync(AcceptConductRequest request, CancellationToken cancellationToken)
    {
        var auditor = await auditors.FindByUserAsync(access.UserId, cancellationToken);
        if (auditor is null || auditor.Status == AuditorStatus.Ended)
        {
            return AuditorsErrors.NotAnAuditor;
        }

        if (!string.Equals(request.FullName!.Trim(), auditor.FullName, StringComparison.OrdinalIgnoreCase))
        {
            return AuditorsErrors.Field("conduct.name_mismatch", nameof(request.FullName), $"Type your name as {auditor.FullName}.");
        }

        var current = await conduct.CurrentAsync(cancellationToken);
        if (!auditor.HasAccepted(current.Version))
        {
            auditor.AcceptConduct(current.Version, access.Now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                new AuditRecord("Approve", AuditorService.EntityType, auditor.FullName, auditor.Id, $"Code of conduct {current.Version} accepted."),
                cancellationToken);
        }

        return await GetAsync(cancellationToken);
    }

    private async Task<IEnumerable<Auditor>> PoolAsync(CancellationToken cancellationToken) =>
        (await auditors.ListAsync(cancellationToken)).Where(a => a.Status != AuditorStatus.Ended);

    private static ConductAcceptance Acceptance(Auditor auditor, CodeOfConduct current) => new(
        auditor.Id, auditor.FullName, auditor.Employment.ToString(), auditor.HasAccepted(current.Version) ? auditor.ConductAcceptedAt : null);
}
