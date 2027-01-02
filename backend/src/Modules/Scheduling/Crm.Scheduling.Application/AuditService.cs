using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.Scheduling.Application;

/// <summary>
/// Every audit from payment to closure, and the changes Operations make to one that is booked:
/// move it, give it to someone else, or call it off (SRS FR-SCH-12).
/// </summary>
public sealed class AuditService(
    IAuditRepository audits,
    IOfferRepository offers,
    IPortalRepository portals,
    ISchedulingUnitOfWork unitOfWork,
    AuditIntake intake,
    SchedulingReader reader,
    AllocationService allocation,
    OfferService offerService,
    ISchedulingFeed feed,
    SchedulingAccess access,
    IAuditTrail audit)
{
    /// <summary>Kept on the offer. The check that failed may name the secret date, so it is not repeated.</summary>
    public const string NotFreeReason = "Not eligible on the new dates";

    private const string EntityType = "Audit";

    public async Task<Result<AuditListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Scheduling.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var rights = await access.RightsAsync(cancellationToken);
        await intake.RefreshAsync(cancellationToken);
        var all = await audits.ListAsync(null, cancellationToken);
        var items = await reader.ToItemsAsync(all, rights, cancellationToken);
        var moved = await audits.CountReschedulesAsync(cancellationToken);
        items = [.. items.Select(i => i with { TimesRescheduled = moved.GetValueOrDefault(i.AuditId) })];
        var view = await access.PortalViewAsync(cancellationToken);
        if (view != PortalView.None)
        {
            var references = (await portals.ListAsync(cancellationToken)).ToDictionary(r => r.AuditId, r => r.Reference);
            var seen = all.Where(a => view.Sees(a)).Select(a => a.Id).ToHashSet();
            items = [.. items.Select(i => seen.Contains(i.AuditId) ? i with { PortalReference = references.GetValueOrDefault(i.AuditId) } : i)];
        }

        return new AuditListResponse(items, rights.SetDates);
    }

    public async Task<Result<AuditDetail>> GetAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Scheduling.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        return await audits.FindAsync(auditId, cancellationToken) is { } found
            ? await ToDetailAsync(found, await access.RightsAsync(cancellationToken), cancellationToken)
            : SchedulingErrors.AuditNotFound;
    }

    /// <summary>
    /// Moves a booked audit. Every check runs again for its auditor on the new dates; when they no
    /// longer pass, the auditor is taken off and the audit goes back to allocation.
    /// </summary>
    public async Task<Result<RescheduleResponse>> RescheduleAsync(Guid auditId, RescheduleRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (found, rights) = loaded.Value;
        var wanted = request.Dates!;
        var communication = Enum.Parse<CommunicationType>(wanted.Communication!);
        if (!rights.MaySet(communication) || !rights.SeesDateOf(found))
        {
            return SchedulingErrors.SecretDate;
        }

        if (found.Status != AuditStatus.Scheduled || found.AuditorId is not { } auditorId)
        {
            return SchedulingErrors.NotBooked;
        }

        var dates = new AuditDates(communication, wanted.WindowFrom, wanted.WindowTo, wanted.FirstDay!.Value, wanted.ClientConfirmed);
        var names = await reader.NamesAsync([found], [auditorId], cancellationToken);
        if (allocation.CheckDates(found, dates, names) is { } problem)
        {
            return problem;
        }

        var wasSecret = found.IsSecret;
        var terms = new AuditChangeTerms(request.RequestedBy!, request.Charge, request.Reason!.Trim());
        if (found.Reschedule(dates, terms, access.UserId, access.Now) is not { } change)
        {
            return SchedulingErrors.Field("audits.dates_invalid", "FirstDay", "Choose a day inside the date range.");
        }

        audits.Add(change);
        var kept = await allocation.CheckAsync(found, auditorId, names, cancellationToken) is { Eligible: true };
        if (!kept)
        {
            await WithdrawOffersAsync(found.Id, NotFreeReason, cancellationToken);
            found.Unassign(access.Now, NotFreeReason);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The audit log can be read by people who may not know a secret date. The reason may name it, so both stay out.
        var secret = wasSecret || found.IsSecret;
        await audit.WriteAsync(
            new AuditRecord(
                "Update", EntityType, found.Number, found.Id,
                (secret ? "Audit rescheduled. The date and the reason are not recorded here." : $"Audit rescheduled to {dates.FirstDay:dd MMM yyyy}.")
                + (kept ? string.Empty : $" {names.Auditor(auditorId).Name} is not eligible on the new dates and was removed."),
                secret ? null : terms.Reason),
            cancellationToken);
        return new RescheduleResponse(kept, await ToDetailAsync(found, rights, cancellationToken));
    }

    /// <summary>Takes the audit back from its auditor, so that another can be chosen.</summary>
    public async Task<Result<AuditDetail>> ReassignAsync(Guid auditId, ReasonRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (found, rights) = loaded.Value;
        if ((await offers.ListForAuditAsync(auditId, cancellationToken)).FirstOrDefault(o => o.Status == OfferStatus.Accepted) is not { } accepted)
        {
            return SchedulingErrors.NotAssigned;
        }

        var removed = await offerService.RemoveAuditorAsync(accepted.Id, request, cancellationToken);
        return removed.IsFailure ? removed.Error! : await ToDetailAsync(found, rights, cancellationToken);
    }

    public async Task<Result<AuditDetail>> CancelAsync(Guid auditId, CancelAuditRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (found, rights) = loaded.Value;
        var terms = new AuditChangeTerms(request.RequestedBy!, request.Charge, request.Reason!.Trim());
        if (!found.Cancel(terms, access.Now))
        {
            return SchedulingErrors.CannotCancel;
        }

        await WithdrawOffersAsync(found.Id, "Audit cancelled", cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, "Audit cancelled.", terms.Reason), cancellationToken);
        return await ToDetailAsync(found, rights, cancellationToken);
    }

    private async Task<Result<(Audit Audit, SchedulingRights Rights)>> LoadAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        if (!rights.SetDates || !await access.MayAsync(Permissions.Scheduling.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        return await audits.FindAsync(auditId, cancellationToken) is { } found ? (found, rights) : SchedulingErrors.AuditNotFound;
    }

    /// <summary>Reasons typed by someone who knew the date, for a visit that is still to come.</summary>
    private static bool MayNameDate(AuditEvent step) =>
        step.Kind == AuditEventKind.Rescheduled || (step.Kind == AuditEventKind.Reassigned && step.Detail != NotFreeReason);

    private static bool IsReview(AuditEvent step) =>
        step.Kind is AuditEventKind.UnderReview or AuditEventKind.Returned or AuditEventKind.ReviewApproved;

    private async Task WithdrawOffersAsync(Guid auditId, string reason, CancellationToken cancellationToken)
    {
        foreach (var offer in await offers.ListForAuditAsync(auditId, cancellationToken))
        {
            offer.Withdraw(reason, access.Now);
        }
    }

    private async Task<AuditDetail> ToDetailAsync(Audit found, SchedulingRights rights, CancellationToken cancellationToken)
    {
        var made = rights.Read ? await offers.ListForAuditAsync(found.Id, cancellationToken) : null;
        Guid[] auditorIds = [.. (made ?? []).Select(o => o.AuditorId), .. found.AuditorId is { } assigned ? [assigned] : Array.Empty<Guid>()];
        var names = await reader.NamesAsync([found], auditorIds, cancellationToken);
        var background = await feed.GetBackgroundAsync(found.ProformaId, found.FacilityId, cancellationToken);
        var history = await audits.ListHistoryAsync(found.Id, cancellationToken);

        var clients = await access.MayAsync(Permissions.Enrollment.Read, cancellationToken);
        var quotes = await access.MayAsync(Permissions.Quotation.Read, cancellationToken);
        var billing = await access.MayAsync(Permissions.Billing.Read, cancellationToken);
        var research = await access.MayAsync(Permissions.Research.Read, cancellationToken);

        var reviews = await access.MayAsync(Permissions.Review.Read, cancellationToken);
        var portal = (await access.PortalViewAsync(cancellationToken)).Sees(found);

        var sees = rights.SeesDateOf(found);
        var site = names.Site(found);
        var auditor = found.AuditorId is { } id ? names.Auditor(id) : ((string Name, bool External, string Employment)?)null;
        return new AuditDetail(
            found.Id, found.Number, found.Status.ToString(), names.Company(found), names.Scheme(found), found.Communication?.ToString(),
            SchedulingReader.DateView(found, rights), found.ManDays, found.AuditorId, auditor?.Name, auditor?.Employment,
            found.ClientConfirmed, history.Count(e => e.Kind == AuditEventKind.Rescheduled), names.ReviewNeeded(found),
            new AuditFacility(
                found.FacilityId, names.Facility(found), found.CompanyId, site?.CompanyLegalName ?? names.Company(found), site?.Address,
                background?.Workers ?? 0, background?.Processes ?? [],
                clients && background?.Contact is { } contact
                    ? new AuditSiteContact(contact.Id, contact.Name, PersonalData.MaskPhone(contact.Phone))
                    : null,
                clients),
            new AuditLinks(
                clients && background is not null ? new LinkedRecord(found.EnrollmentId, background.EnrollmentNumber) : null,
                quotes && background is not null ? new LinkedRecord(found.QuotationId, background.QuotationNumber) : null,
                billing && background is not null ? new LinkedRecord(found.ProformaId, background.ProformaNumber, background.ProformaStatus) : null,
                billing && background?.InvoiceId is { } invoiceId ? new LinkedRecord(invoiceId, background.InvoiceNumber!) : null),
            research && background?.Research is { } file ? new AuditResearch(file.Risk, file.Decision, file.Conditions) : null,
            made?.Select(o => SchedulingReader.ToLine(o, found, names)).ToList(),
            [
                .. history.Select(e => new AuditHistoryLine(
                    e.Kind.ToString(), (sees || !MayNameDate(e)) && (reviews || !IsReview(e)) && (portal || e.Kind != AuditEventKind.SubmittedOnPortal) ? e.Detail : null, e.RequestedBy, billing ? e.Charge : null, e.At)),
            ],
            rights.SetDates ? SchedulingReader.EditView(found, rights) : null,
            [.. (site?.ClosedPeriods ?? []).Select(c => new ClosedDays(c.From, c.To, c.Reason))],
            access.Today,
            new AuditRights(
                rights.Allocate && found.Status == AuditStatus.ReadyToSchedule,
                rights.SetDates && sees && found.Status == AuditStatus.Scheduled,
                rights.SetDates && rights.UpdateOffers && found.Status == AuditStatus.Scheduled,
                rights.SetDates && found.CanCancel,
                rights.ToContract().SetSecretDates));
    }
}
