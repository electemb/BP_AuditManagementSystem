using Crm.Auditors.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>
/// Dates and auditors for audits that are paid for (SRS FR-SCH-01 to 07, 10 to 12):
/// set the dates, see who is eligible, then send an offer or assign someone who has agreed.
/// </summary>
public sealed class AllocationService(
    IAuditRepository audits,
    IOfferRepository offers,
    ISchedulingUnitOfWork unitOfWork,
    AuditIntake intake,
    SchedulingReader reader,
    IAuditorRoster roster,
    SchedulingAccess access,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";

    public async Task<AllocationListResponse> ListAsync(CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        if (!rights.Read)
        {
            return new AllocationListResponse([], rights.ToContract());
        }

        await intake.RefreshAsync(cancellationToken);
        var waiting = await audits.ListAsync(AuditStatus.ReadyToSchedule, cancellationToken);
        var offered = (await offers.ListOpenAsync(cancellationToken)).Select(o => o.AuditId).ToHashSet();
        var names = await reader.NamesAsync(waiting, [], cancellationToken);
        return new AllocationListResponse(
            [.. waiting.Select(a => new AllocationListItem(
                a.Id, a.Number, names.Facility(a), names.Company(a), names.Scheme(a),
                offered.Contains(a.Id) ? "Offered" : a.HasDate ? "ChooseAuditor" : "SetDates"))],
            rights.ToContract());
    }

    public async Task<Result<AllocationDetail>> GetAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        if (!rights.Read)
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        return await audits.FindAsync(auditId, cancellationToken) is { } found
            ? await ToDetailAsync(found, rights, cancellationToken)
            : SchedulingErrors.AuditNotFound;
    }

    public async Task<Result<AllocationDetail>> SetDatesAsync(Guid auditId, SetDatesRequest request, CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        var communication = Enum.Parse<CommunicationType>(request.Communication!);
        if (!rights.Read || !rights.SetDates)
        {
            return SchedulingErrors.NotAllowed;
        }

        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        // Someone who may not know the date as it stands may not replace it either.
        if (!rights.MaySet(communication) || (found.HasDate && !rights.SeesDateOf(found)))
        {
            return SchedulingErrors.SecretDate;
        }

        if (found.Status != AuditStatus.ReadyToSchedule)
        {
            return SchedulingErrors.NotWaiting;
        }

        if ((await offers.ListForAuditAsync(auditId, cancellationToken)).Any(o => o.IsOpen))
        {
            return SchedulingErrors.OfferWaiting;
        }

        var dates = new AuditDates(communication, request.WindowFrom, request.WindowTo, request.FirstDay!.Value, request.ClientConfirmed);
        var names = await reader.NamesAsync([found], [], cancellationToken);
        if (CheckDates(found, dates, names) is { } problem)
        {
            return problem;
        }

        var change = found.SetDates(dates, access.UserId, access.Now);
        if (change is null)
        {
            return SchedulingErrors.Field("audits.dates_invalid", "FirstDay", "Choose a day inside the date range.");
        }

        audits.Add(change);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The audit log can be read by people who may not know a secret date, so the day is left out of it.
        var detail = found.IsSecret ? "Audit date changed. The date is not recorded here." : $"Audit date set to {dates.FirstDay:dd MMM yyyy}.";
        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, detail), cancellationToken);
        return await ToDetailAsync(found, rights, cancellationToken);
    }

    public async Task<Result<OfferLine>> SendOfferAsync(Guid auditId, SendOfferRequest request, CancellationToken cancellationToken)
    {
        // The usual choices, or the time the organisation has set for itself.
        if (!Offer.ExpiryChoices.Contains(request.ExpiresInHours)
            && request.ExpiresInHours != (await reader.SettingsAsync(cancellationToken)).OfferExpiryHours)
        {
            return SchedulingErrors.Field("offers.expiry", nameof(request.ExpiresInHours), "Choose one of the times listed.");
        }

        var prepared = await PrepareAsync(auditId, request.AuditorId, cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared.Error!;
        }

        var (found, candidate, names) = prepared.Value;
        var offer = Offer.Create(
            await NextOfferNumberAsync(cancellationToken), found.Id, candidate.Auditor.Id, FeeFor(candidate, request.Fee),
            request.ExpiresInHours, request.Channels!, request.Note, access.UserId, access.Today, access.Now);
        offers.Add(offer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Create", EntityType, found.Number, found.Id, $"Offer {offer.Number} created for {candidate.Auditor.FullName}."), cancellationToken);
        return SchedulingReader.ToLine(offer, found, names);
    }

    /// <summary>What is wrong with a first day, whoever takes the audit: it has passed, or the facility is closed. Null when it will do.</summary>
    internal Error? CheckDates(Audit found, AuditDates dates, AuditNames names)
    {
        if (dates.FirstDay < access.Today)
        {
            return SchedulingErrors.Field("audits.date_past", "FirstDay", "The first day cannot be in the past.");
        }

        var lastDay = found.LastDayFrom(dates.FirstDay);
        return dates.Communication != CommunicationType.Unannounced
            && names.Site(found)?.ClosedPeriods.FirstOrDefault(c => c.From <= lastDay && dates.FirstDay <= c.To) is { } closed
            ? SchedulingErrors.Field(
                "audits.facility_closed", "FirstDay", $"The factory is closed from {closed.From:dd MMM yyyy} to {closed.To:dd MMM yyyy}.")
            : null;
    }

    /// <summary>
    /// Checks one auditor against one audit as things stand now. Used when an offer is accepted,
    /// because a conflict or a clash may have appeared since it was sent (SRS FR-SCH-11).
    /// </summary>
    public async Task<EligibilityResult?> CheckAsync(Audit found, Guid auditorId, AuditNames names, CancellationToken cancellationToken)
    {
        if (await roster.FindAsync(auditorId, cancellationToken) is not { } auditor || await CaseAsync(found, names, cancellationToken) is not { } subject)
        {
            return null;
        }

        return Eligibility.Check(subject, auditor);
    }

    private async Task<Result<(Audit Audit, EligibilityResult Candidate, AuditNames Names)>> PrepareAsync(
        Guid auditId, Guid auditorId, CancellationToken cancellationToken)
    {
        var rights = await access.RightsAsync(cancellationToken);
        if (!rights.Read || !rights.Allocate)
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        if (found.Status != AuditStatus.ReadyToSchedule)
        {
            return SchedulingErrors.NotWaiting;
        }

        if (!found.HasDate)
        {
            return SchedulingErrors.NoDates;
        }

        if ((await offers.ListForAuditAsync(auditId, cancellationToken)).Any(o => o.IsOpen))
        {
            return SchedulingErrors.OfferWaiting;
        }

        var names = await reader.NamesAsync([found], [auditorId], cancellationToken);
        if (await CheckAsync(found, auditorId, names, cancellationToken) is not { } candidate)
        {
            return SchedulingErrors.AuditorNotFound;
        }

        return candidate.Eligible ? (found, candidate, names) : SchedulingErrors.NotEligible;
    }

    /// <summary>An employee is never paid a fee. An external auditor gets what was entered, or else their agreed rate.</summary>
    private static decimal FeeFor(EligibilityResult candidate, decimal? entered) =>
        candidate.Auditor.External ? entered ?? candidate.Fee : 0m;

    private async Task<string> NextOfferNumberAsync(CancellationToken cancellationToken) =>
        Offer.NumberFor(await audits.NextNumberAsync(AuditIntake.OfferSeries, 0, cancellationToken));

    private async Task<EligibilityCase?> CaseAsync(Audit found, AuditNames names, CancellationToken cancellationToken)
    {
        if (found.Schedule is not { } schedule || names.Site(found) is not { } site)
        {
            return null;
        }

        // Audits that are under way or done still count, for the rotation period and for overlapping days.
        var booked = (await audits.ListAsync(null, cancellationToken))
            .Where(a => a.Id != found.Id && a.Status != AuditStatus.Cancelled && a.AuditorId is not null && a.Schedule is not null)
            .Select(a => new Booking(a.Id, a.Number, a.AuditorId!.Value, a.CompanyId, a.Schedule!.FirstDay, a.LastDayFrom(a.Schedule.FirstDay)))
            .ToList();
        return new EligibilityCase(
            found.SchemeCode, names.Scheme(found), found.CompanyId, found.PayingCompanyId, found.ManDays, schedule.FirstDay, site,
            (await reader.SettingsAsync(cancellationToken)).RotationMonths, booked);
    }

    private async Task<AllocationDetail> ToDetailAsync(Audit found, SchedulingRights rights, CancellationToken cancellationToken)
    {
        var history = await offers.ListForAuditAsync(found.Id, cancellationToken);
        var names = await reader.NamesAsync([found], [.. history.Select(o => o.AuditorId)], cancellationToken);
        var sees = rights.SeesDateOf(found);
        var site = names.Site(found);

        IReadOnlyList<CandidateLine> candidates = [];
        if (found.Status == AuditStatus.ReadyToSchedule && await CaseAsync(found, names, cancellationToken) is { } subject)
        {
            candidates =
            [
                .. Eligibility.Rank(subject, await roster.ListAsync(cancellationToken)).Select(r => new CandidateLine(
                    r.Auditor.Id, r.Auditor.FullName, r.Auditor.External ? "External" : "Internal", r.Auditor.Employment, r.Auditor.FirmName, r.Auditor.BaseCity,
                    r.Eligible, r.DistanceKm, r.LocalLanguage, r.SpeaksLocal, r.Cost, r.Fee,
                    history.FirstOrDefault(o => o.AuditorId == r.Auditor.Id && o.Status is OfferStatus.Declined or OfferStatus.Expired)?.Status.ToString(),
                    // The details name dates, so a reader who may not know the date gets the outcome only.
                    [.. r.Rules.Select(rule => new RuleLine(rule.Passed, rule.Rule, sees ? rule.Detail : rule.Passed ? "Passed" : "Not passed"))])),
            ];
        }

        var lines = history.Select(o => SchedulingReader.ToLine(o, found, names)).ToList();
        return new AllocationDetail(
            found.Id, found.Number, found.Status.ToString(), found.CompanyId, names.Company(found), site?.CompanyLegalName ?? names.Company(found),
            names.Facility(found), site?.City, names.Scheme(found), found.ManDays, found.Communication?.ToString(),
            SchedulingReader.DateView(found, rights), found.ClientConfirmed,
            SchedulingReader.EditView(found, rights),
            [.. (site?.ClosedPeriods ?? []).Select(c => new ClosedDays(c.From, c.To, c.Reason))],
            lines.Find(l => l.Status == nameof(OfferStatus.Offered)),
            candidates, lines, access.Today, (await reader.SettingsAsync(cancellationToken)).OfferExpiryHours, rights.ToContract());
    }
}
