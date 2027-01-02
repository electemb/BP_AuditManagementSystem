using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Portals.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using FluentValidation;

namespace Crm.Scheduling.Application;

/// <summary>
/// Where each audit stands on the portal of its scheme: the reference, the stages, the submission and
/// the release of the report (SRS FR-PRT-02 to 04, FR-REV-05 and 06). The auditor of the audit and
/// Operations keep the record; only Operations release the report.
/// </summary>
public sealed class PortalService(
    IAuditRepository audits,
    IPortalRepository portals,
    IReviewRepository reviews,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    SchedulingAccess access,
    IAuditorRoster roster,
    IFileStore files,
    IValidator<ReleaseReportRequest> releaseValidator,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";
    private const string FileField = "file";

    public async Task<Result<PortalListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var view = await access.PortalViewAsync(cancellationToken);
        if (view == PortalView.None)
        {
            return SchedulingErrors.NotAllowed;
        }

        var all = (await audits.ListAsync(null, cancellationToken)).Where(a => a.IsAfterFieldwork && view.Sees(a)).ToList();
        var records = (await portals.ListAsync(cancellationToken)).ToDictionary(r => r.AuditId);
        var names = await reader.NamesAsync(all, [.. all.Select(a => a.AuditorId).OfType<Guid>()], cancellationToken);
        return new PortalListResponse(
            [.. all.Select(a => ToLine(a, records.GetValueOrDefault(a.Id), names))],
            await access.MayAsync(Permissions.Portal.Update, cancellationToken),
            access.Today);
    }

    public async Task<Result<AuditPortalDetail>> GetAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        return loaded.IsFailure ? loaded.Error! : await ToDetailAsync(loaded.Value, cancellationToken);
    }

    public async Task<Result<AuditPortalDetail>> SaveReferenceAsync(Guid auditId, PortalReferenceRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadToChangeAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var reading = loaded.Value;
        if (!reading.EditsReference)
        {
            return SchedulingErrors.NotAfterFieldwork;
        }

        if (reading.Record is { } record)
        {
            record.ChangeReference(request.Reference!, request.Link!, access.Today, access.UserId, access.Now);
        }
        else
        {
            record = new PortalRecord(auditId, request.Reference!, request.Link!, reading.Stages, access.Today, access.UserId, access.Now);
            portals.Add(record);
        }

        return await SaveAsync(reading with { Record = record }, $"Portal reference saved: {record.Reference}.", null, cancellationToken);
    }

    public async Task<Result<AuditPortalDetail>> MoveAsync(Guid auditId, PortalStageRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadToChangeAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var reading = loaded.Value;
        if (reading.Record is not { } record)
        {
            return SchedulingErrors.NoPortalReference;
        }

        var reachedOn = request.ReachedOn!.Value;
        if (reachedOn > access.Today)
        {
            return InFuture(nameof(request.ReachedOn));
        }

        var stage = request.Stage!.Value;
        return record.MoveTo(stage, reading.Stages, reachedOn, access.UserId, access.Now)
            ? await SaveAsync(reading, $"Portal stage: {reading.Stages[stage]}, reached on {Day(reachedOn)}.", null, cancellationToken)
            : SchedulingErrors.StageReached;
    }

    /// <summary>The auditor's work is submitted on the portal. It is done there; this records that it happened, and when.</summary>
    public async Task<Result<AuditPortalDetail>> SubmitAsync(Guid auditId, PortalSubmissionRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadToChangeAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var reading = loaded.Value;
        var found = reading.Audit;
        if (!reading.ReadyToSubmit)
        {
            return SchedulingErrors.NotReadyToSubmit;
        }

        if (reading.Record is not { } record)
        {
            return SchedulingErrors.NoPortalReference;
        }

        var submittedOn = request.SubmittedOn!.Value;
        if (submittedOn > access.Today)
        {
            return InFuture(nameof(request.SubmittedOn));
        }

        if (submittedOn < found.Schedule?.FirstDay)
        {
            return SchedulingErrors.Field("portal.before_visit", nameof(request.SubmittedOn), "The submission cannot be before the audit started.");
        }

        if (!record.Submit(submittedOn, reading.Stages, access.Today, access.UserId, access.Now))
        {
            return SchedulingErrors.NotReadyToSubmit;
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        found.SubmitOnPortal($"{record.Reference}, on {Day(submittedOn)}{(note is null ? string.Empty : $". {note}")}", access.Now);
        return await SaveAsync(reading, $"Submitted on the portal on {Day(submittedOn)}.", note, cancellationToken);
    }

    /// <summary>Gives the client the report: a private link to the stored copy, or word that it is on the portal.</summary>
    public async Task<Result<AuditPortalDetail>> ReleaseAsync(Guid auditId, ReleaseReportRequest request, UploadFile? report, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Release.Create, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var valid = await releaseValidator.ValidateAsync(request, cancellationToken);
        if (!valid.IsValid)
        {
            return Error.Validation(
                "request.invalid",
                "Some fields need your attention.",
                valid.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var reading = loaded.Value;
        var found = reading.Audit;
        if (found.Status != AuditStatus.SubmittedOnPortal || reading.Record is not { SubmittedOn: { } submittedOn } record)
        {
            return SchedulingErrors.NotReadyToRelease;
        }

        var method = Enum.Parse<ReleaseMethod>(request.Method!);
        var publishedOn = request.PublishedOn!.Value;
        if (publishedOn > access.Today)
        {
            return InFuture(nameof(request.PublishedOn));
        }

        if (publishedOn < submittedOn)
        {
            return SchedulingErrors.Field(
                "portal.before_submission", nameof(request.PublishedOn), $"The report cannot be published before the submission on {Day(submittedOn)}.");
        }

        if (method == ReleaseMethod.SecureLink)
        {
            if (reading.Scheme is not { StoresReport: true })
            {
                return SchedulingErrors.Field("portal.no_copy", nameof(request.Method), "The terms of this scheme do not allow a stored copy of the report.");
            }

            if (report is null)
            {
                return SchedulingErrors.Field("portal.report_required", FileField, "Add the report.");
            }

            if (UploadRules.Check(report, FileField) is { } badFile)
            {
                return badFile;
            }
        }

        var stored = method == ReleaseMethod.SecureLink
            ? await files.SaveAsync(report!.Content, report.FileName, report.ContentType, cancellationToken)
            : null;
        if (!record.Release(
                method, publishedOn, stored is null ? null : new StoredReport(stored.Id, stored.FileName), reading.Stages, access.Today, access.UserId, access.Now)
            || !found.ReleaseReport(method == ReleaseMethod.SecureLink ? "By secure link" : "By portal notice", access.Now))
        {
            return SchedulingErrors.NotReadyToRelease;
        }

        var token = stored is null ? null : NewToken();
        if (token is not null)
        {
            record.IssueReportLink(Hash(token), access.UserId, access.Now);
        }

        var saved = await SaveAsync(
            reading, $"Report released {(stored is null ? "by portal notice" : $"by secure link, with a copy of {stored.FileName}")}.", null, cancellationToken);
        return saved.IsFailure ? saved.Error! : saved.Value with { LinkToken = token };
    }

    /// <summary>A new link for the client. Any earlier link stops working.</summary>
    public async Task<Result<AuditPortalDetail>> IssueLinkAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Release.Update, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var token = NewToken();
        if (loaded.Value.Record is not { } record || !record.IssueReportLink(Hash(token), access.UserId, access.Now))
        {
            return SchedulingErrors.NoStoredReport;
        }

        var saved = await SaveAsync(loaded.Value, "A new link to the report was made for the client.", null, cancellationToken);
        return saved.IsFailure ? saved.Error! : saved.Value with { LinkToken = token };
    }

    /// <summary>Asks the auditor of a late audit for an update. Nothing is sent from here yet, so the request is kept in the audit log.</summary>
    public async Task<Result<PortalLine>> RemindAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Portal.Update, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (found, record, scheme) = (loaded.Value.Audit, loaded.Value.Record, loaded.Value.Scheme);
        if (found.AuditorId is not { } auditorId || LateDays(found, record, scheme) is null)
        {
            return SchedulingErrors.NotLate;
        }

        var names = await reader.NamesAsync([found], [auditorId], cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, found.Number, found.Id, $"Reminder to update the portal stage queued for {names.Auditor(auditorId).Name}."),
            cancellationToken);
        return ToLine(found, record, names);
    }

    /// <summary>The stored copy of the portal report.</summary>
    public async Task<Result<StoredFileContent>> OpenReportAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        if (loaded.Value.Record?.ReportFileId is not { } fileId || await files.OpenAsync(fileId, cancellationToken) is not { } content)
        {
            return SchedulingErrors.NoStoredReport;
        }

        var found = loaded.Value.Audit;
        await audit.WriteAsync(new AuditRecord("File view", EntityType, found.Number, found.Id, $"Opened the report {content.Info.FileName}."), cancellationToken);
        return content;
    }

    /// <summary>What a client sees on their link, with no account.</summary>
    public async Task<Result<ClientReportResponse>> GetForClientAsync(string token, CancellationToken cancellationToken)
    {
        var opened = await FindByTokenAsync(token, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error!;
        }

        var (found, record) = opened.Value;
        var names = await reader.NamesAsync([found], [], cancellationToken);
        return new ClientReportResponse(
            names.Scheme(found), names.Facility(found), names.SchemeOf(found)?.PortalName ?? found.SchemeCode, record.Reference,
            record.PublishedOn!.Value, record.ReportFileName!, record.ReportLinkExpiresAt!.Value);
    }

    public async Task<Result<StoredFileContent>> OpenForClientAsync(string token, CancellationToken cancellationToken)
    {
        var opened = await FindByTokenAsync(token, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error!;
        }

        var (found, record) = opened.Value;
        if (await files.OpenAsync(record.ReportFileId!.Value, cancellationToken) is not { } content)
        {
            return SchedulingErrors.NoStoredReport;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", EntityType, found.Number, found.Id, $"The client opened the report {content.Info.FileName} from their link."), cancellationToken);
        return content;
    }

    private static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Day(DateOnly day) => day.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    private static Error InFuture(string field) => SchedulingErrors.Field("portal.in_future", field, "The date cannot be in the future.");

    private async Task<Result<(Audit Audit, PortalRecord Record)>> FindByTokenAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100
            || await portals.FindByLinkAsync(Hash(token), cancellationToken) is not { ReportFileId: not null } record
            || await audits.FindAsync(record.AuditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.ReportLinkNotFound;
        }

        return record.ReportLinkExpiresAt > access.Now ? (found, record) : SchedulingErrors.ReportLinkExpired;
    }

    /// <summary>An audit with its portal record, and what the signed-in user may do with it.</summary>
    /// <param name="Office">They keep the portal records of every audit: Operations.</param>
    /// <param name="Mine">They are its auditor.</param>
    private sealed record Reading(Audit Audit, PortalRecord? Record, SchemeSummary? Scheme, bool ReviewNeeded, bool ReviewApproved, bool Office, bool Mine)
    {
        public IReadOnlyList<string> Stages => Scheme?.Stages ?? [];

        public bool Works => Office || Mine;

        /// <summary>While a Reviewer has the audit, and after it, the auditor asks Operations to correct the reference.</summary>
        public bool EditsReference => Office ? Audit.IsAfterFieldwork : Mine && Audit.AwaitsSubmission;

        public bool ReadyToSubmit => Works && Audit.CanSubmitOnPortal(ReviewNeeded, ReviewApproved);
    }

    private async Task<Result<Reading>> LoadAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        // Someone in the office can be an auditor as well, so this is asked of everyone.
        var mine = found.AuditorId is { } auditorId && (await roster.FindByUserAsync(access.UserId, cancellationToken))?.Id == auditorId;
        if (!mine)
        {
            var view = await access.PortalViewAsync(cancellationToken);
            if (!view.Sees(found))
            {
                // Someone else's audit does not exist for an auditor.
                return view == PortalView.None ? SchedulingErrors.AuditNotFound : SchedulingErrors.NotReleased;
            }
        }

        var names = await reader.NamesAsync([found], [], cancellationToken);
        return new Reading(
            found,
            await portals.FindAsync(auditId, cancellationToken),
            names.SchemeOf(found),
            names.ReviewNeeded(found),
            await reviews.FindAsync(auditId, cancellationToken) is { Status: ReviewStatus.Approved },
            await access.MayAsync(Permissions.Portal.Update, cancellationToken),
            mine);
    }

    private async Task<Result<Reading>> LoadToChangeAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        return loaded.IsFailure || loaded.Value.Works ? loaded : SchedulingErrors.NotAllowed;
    }

    private async Task<Result<AuditPortalDetail>> SaveAsync(Reading reading, string summary, string? reason, CancellationToken cancellationToken)
    {
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(new AuditRecord("Update", EntityType, reading.Audit.Number, reading.Audit.Id, summary, reason), cancellationToken);
        return await ToDetailAsync(reading, cancellationToken);
    }

    /// <summary>Days without an update when that is too long. Nothing is late once the report is out.</summary>
    private int? LateDays(Audit found, PortalRecord? record, SchemeSummary? scheme) =>
        record is not null && scheme is not null && found.IsAfterFieldwork && !found.IsReleased
        && access.Today.DayNumber - record.LastUpdateOn.DayNumber is var days && days > scheme.LateAfterDays
            ? days
            : null;

    private PortalLine ToLine(Audit found, PortalRecord? record, AuditNames names)
    {
        var scheme = names.SchemeOf(found);
        return new PortalLine(
            found.Id, found.Number, names.Company(found), names.Facility(found), names.Scheme(found),
            found.AuditorId is { } id ? names.Auditor(id).Name : string.Empty, found.Status.ToString(),
            scheme?.PortalName ?? found.SchemeCode, scheme?.PortalUrl ?? string.Empty, record?.Reference, record?.Link,
            scheme?.Stages ?? [], record?.Stage, record?.LastUpdateOn, LateDays(found, record, scheme) is not null, record?.SubmittedOn, record?.PublishedOn);
    }

    private async ValueTask<AuditPortalDetail> ToDetailAsync(Reading reading, CancellationToken cancellationToken)
    {
        var (found, record, scheme) = (reading.Audit, reading.Record, reading.Scheme);
        var steps = record?.Steps.ToDictionary(s => s.Stage) ?? [];
        return new AuditPortalDetail(
            found.Id,
            scheme?.Name ?? found.SchemeCode,
            scheme?.PortalName ?? found.SchemeCode,
            scheme?.PortalUrl ?? string.Empty,
            record?.Reference,
            record?.Link,
            [
                .. reading.Stages.Select((name, i) => steps.TryGetValue(i, out var step)
                    ? new PortalStageView(step.Name, true, step.ReachedOn)
                    : new PortalStageView(name, record is not null && i <= record.Stage, null)),
            ],
            record?.Stage,
            record?.LastUpdateOn,
            LateDays(found, record, scheme),
            scheme?.LateAfterDays ?? 0,
            record?.SubmittedOn,
            record?.PublishedOn,
            scheme?.StoresReport ?? false,
            record?.ReportFileName,
            record?.ReleasedThrough?.ToString(),
            record?.ReportLinkExpiresAt,
            reading.Works ? found.Schedule?.FirstDay : null,
            access.Today,
            new PortalRights(
                reading.EditsReference,
                reading.Works && record is not null && record.Stage < reading.Stages.Count - 1,
                reading.ReadyToSubmit && record is not null,
                found.Status == AuditStatus.SubmittedOnPortal && await access.MayAsync(Permissions.Release.Create, cancellationToken),
                record?.ReportFileId is not null && await access.MayAsync(Permissions.Release.Update, cancellationToken)));
    }
}
