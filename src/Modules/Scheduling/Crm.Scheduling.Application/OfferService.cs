using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.Scheduling.Application;

/// <summary>
/// Offers as Operations follow them (SRS FR-SCH-07, 10, 12). Auditors answer for themselves,
/// signed in: see <see cref="MyWorkService"/>.
/// </summary>
public sealed class OfferService(
    IAuditRepository audits,
    IOfferRepository offers,
    ISchedulingUnitOfWork unitOfWork,
    AuditIntake intake,
    SchedulingReader reader,
    SchedulingAccess access,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";

    public async Task<OfferListResponse> ListAsync(CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        if (!rights.Read)
        {
            return new OfferListResponse([], false, false);
        }

        await intake.RefreshAsync(cancellationToken);
        var all = await offers.ListAsync(cancellationToken);
        var subjects = (await audits.FindManyAsync([.. all.Select(o => o.AuditId).Distinct()], cancellationToken)).ToDictionary(a => a.Id);
        var names = await reader.NamesAsync([.. subjects.Values], [.. all.Select(o => o.AuditorId)], cancellationToken);

        return new OfferListResponse(
            [.. all.Where(o => subjects.ContainsKey(o.AuditId)).Select(o => SchedulingReader.ToLine(o, subjects[o.AuditId], names))],
            rights.Allocate,
            rights.UpdateOffers);
    }

    /// <summary>Asks the auditor again. Nothing is sent from here yet, so the request is kept in the audit log.</summary>
    public async Task<Result<OfferLine>> RemindAsync(Guid id, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (offer, found, names) = loaded.Value;
        if (!offer.IsOpen)
        {
            return SchedulingErrors.OfferClosed;
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, found.Number, found.Id, $"Reminder for offer {offer.Number} queued for {names.Auditor(offer.AuditorId).Name}."),
            cancellationToken);
        return SchedulingReader.ToLine(offer, found, names);
    }

    public async Task<Result<OfferLine>> WithdrawAsync(Guid id, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (offer, found, names) = loaded.Value;
        if (!offer.IsOpen)
        {
            return SchedulingErrors.OfferClosed;
        }

        offer.Withdraw(null, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, $"Offer {offer.Number} withdrawn."), cancellationToken);
        return SchedulingReader.ToLine(offer, found, names);
    }

    /// <summary>Takes the audit back from the auditor who accepted, so another can be chosen (SRS FR-SCH-12).</summary>
    public async Task<Result<OfferLine>> RemoveAuditorAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (offer, found, names) = loaded.Value;
        if (offer.Status != OfferStatus.Accepted || found.Status != AuditStatus.Scheduled || found.AuditorId != offer.AuditorId)
        {
            return SchedulingErrors.NotAssigned;
        }

        offer.Withdraw(request.Reason, access.Now);
        found.Unassign(access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, found.Number, found.Id, $"{names.Auditor(offer.AuditorId).Name} removed from the audit.", request.Reason!.Trim()),
            cancellationToken);
        return SchedulingReader.ToLine(offer, found, names);
    }

    private async Task<Result<(Offer Offer, Audit Audit, AuditNames Names)>> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        if (!rights.Read || !rights.UpdateOffers)
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        if (await offers.FindAsync(id, cancellationToken) is not { } offer)
        {
            return SchedulingErrors.OfferNotFound;
        }

        if (await audits.FindAsync(offer.AuditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        return (offer, found, await reader.NamesAsync([found], [offer.AuditorId], cancellationToken));
    }

}
