using Crm.Auditors.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>
/// An auditor's own offers and booked audits, and their answers (SRS FR-SCH-10, 11).
/// Everything here is limited to the auditor behind the signed-in user.
/// </summary>
public sealed class MyWorkService(
    IAuditRepository audits,
    IOfferRepository offers,
    ISchedulingUnitOfWork unitOfWork,
    AuditIntake intake,
    SchedulingReader reader,
    AllocationService allocation,
    SchedulingAccess access,
    IAuditorRoster roster,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";

    public async Task<Result<MyWorkResponse>> GetAsync(CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { } me)
        {
            return SchedulingErrors.NotAnAuditor;
        }

        await intake.RefreshAsync(cancellationToken);
        var mine = await offers.ListForAuditorAsync(me.Id, cancellationToken);
        var booked = await audits.ListBookedAsync(me.Id, cancellationToken);
        var offered = (await audits.FindManyAsync([.. mine.Select(o => o.AuditId).Distinct()], cancellationToken)).ToDictionary(a => a.Id);
        var after = (await audits.ListForAuditorAsync(me.Id, cancellationToken))
            .Where(a => a.IsAfterFieldwork)
            .ToList();
        var names = await reader.NamesAsync([.. offered.Values, .. booked, .. after], [], cancellationToken);

        return new MyWorkResponse(
            [.. mine.Where(o => offered.ContainsKey(o.AuditId)).Select(o => ToLine(o, offered[o.AuditId], me, names))],
            [.. booked.Where(a => a.Schedule is not null).OrderBy(a => a.Schedule!.FirstDay).Select(a => ToLine(a, names))],
            LatestFirst(closed: false),
            LatestFirst(closed: true),
            me.External,
            me.ConductAccepted,
            me.BaseCity,
            Offer.DeclineReasons,
            access.Today,
            (await reader.SettingsAsync(cancellationToken)).CheckInRadiusMetres);

        List<MyAuditLine> LatestFirst(bool closed) =>
        [
            .. after.Where(a => a.Schedule is not null && a.Status == AuditStatus.Closed == closed)
                .OrderByDescending(a => a.Schedule!.FirstDay).Select(a => ToLine(a, names)),
        ];
    }

    /// <summary>
    /// Accepts the offer and books the audit, after every check has run again. An auditor who
    /// answers that they have a conflict declines instead, and the conflict goes on their record.
    /// </summary>
    public async Task<Result<MyReplyResponse>> AcceptAsync(Guid id, MyAcceptRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (offer, found, me) = loaded.Value;
        if (request.Conflict == true)
        {
            await roster.DeclareConflictAsync(me.Id, found.CompanyId, request.ConflictDetails!.Trim(), cancellationToken);
            return await DeclineAsync(offer, found, Offer.ConflictReason, $"Offer declined by {me.FullName}, who declared a conflict of interest.", cancellationToken);
        }

        if (found.Status != AuditStatus.ReadyToSchedule)
        {
            return SchedulingErrors.NotWaiting;
        }

        var names = await reader.NamesAsync([found], [me.Id], cancellationToken);
        var check = await allocation.CheckAsync(found, me.Id, names, cancellationToken);
        if (check is not { Eligible: true })
        {
            // The offer cannot stand, so it goes back to Operations with the reason.
            var why = check?.Rules.FirstOrDefault(r => !r.Passed)?.Detail ?? "The audit dates are no longer set";
            offer.Withdraw(why, access.Now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                new AuditRecord("Update", EntityType, found.Number, found.Id, $"Offer {offer.Number} withdrawn when {me.FullName} tried to accept: the checks no longer pass.", why),
                cancellationToken);
            return Error.Conflict("offers.no_longer_passes", $"The checks no longer pass: {why}. The offer went back to Operations.");
        }

        offer.Accept(Offer.InAppReply, access.Now);
        found.Assign(me.Id, access.Now, me.FullName);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Approve", EntityType, found.Number, found.Id, $"Offer accepted by {me.FullName}."), cancellationToken);
        return new MyReplyResponse(offer.Status.ToString(), found.Schedule?.FirstDay);
    }

    public async Task<Result<MyReplyResponse>> DeclineAsync(Guid id, MyDeclineRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (offer, found, me) = loaded.Value;
        var reason = string.IsNullOrWhiteSpace(request.Details) ? request.Reason! : $"{request.Reason}: {request.Details.Trim()}";
        return await DeclineAsync(offer, found, reason, $"Offer declined by {me.FullName}.", cancellationToken);
    }

    private async Task<Result<MyReplyResponse>> DeclineAsync(
        Offer offer, Audit found, string reason, string detail, CancellationToken cancellationToken)
    {
        offer.Decline(Offer.InAppReply, reason, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, detail, reason), cancellationToken);
        return new MyReplyResponse(offer.Status.ToString(), null);
    }

    /// <summary>An open offer that was sent to the signed-in auditor. Anyone else's offer does not exist for them.</summary>
    private async Task<Result<(Offer Offer, Audit Audit, RosterAuditor Me)>> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { } me)
        {
            return SchedulingErrors.NotAnAuditor;
        }

        await intake.RefreshAsync(cancellationToken);
        if (await offers.FindAsync(id, cancellationToken) is not { } offer || offer.AuditorId != me.Id)
        {
            return SchedulingErrors.OfferNotFound;
        }

        if (!offer.IsOpen)
        {
            return SchedulingErrors.OfferClosed;
        }

        return await audits.FindAsync(offer.AuditId, cancellationToken) is { } found ? (offer, found, me) : SchedulingErrors.AuditNotFound;
    }

    private static MyAuditLine ToLine(Audit found, AuditNames names)
    {
        var site = names.Site(found);
        return new MyAuditLine(
            found.Id, found.Number, names.Facility(found), names.Company(found), names.Scheme(found), site?.Address, site?.Latitude, site?.Longitude,
            found.Communication?.ToString() ?? nameof(CommunicationType.Announced), found.Schedule!.FirstDay, found.LastDayFrom(found.Schedule.FirstDay),
            found.ManDays, found.Status.ToString());
    }

    private static MyOfferLine ToLine(Offer offer, Audit found, RosterAuditor me, AuditNames names)
    {
        var site = names.Site(found);
        var first = found.Schedule?.FirstDay;

        // Until the offer is accepted, only an announced audit shows its day. The others show the range.
        var announced = found.Communication == CommunicationType.Announced;
        return new MyOfferLine(
            offer.Id, offer.Number, names.Facility(found), names.Company(found), site?.City, names.Scheme(found), found.ManDays,
            found.Communication?.ToString() ?? nameof(CommunicationType.Announced),
            announced ? first : null,
            announced && first is { } day ? found.LastDayFrom(day) : null,
            announced ? null : found.WindowFrom,
            announced ? null : found.WindowTo,
            me.External ? offer.Fee : null,
            Offer.Currency,
            site is { Latitude: { } latitude, Longitude: { } longitude } ? Eligibility.Kilometres(me.Latitude, me.Longitude, latitude, longitude) : null,
            offer.SentOn, offer.ExpiresAt, offer.Note, offer.Status.ToString(), offer.Reason);
    }
}
