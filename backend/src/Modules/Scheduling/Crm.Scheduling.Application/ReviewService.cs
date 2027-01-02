using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using FluentValidation;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.Scheduling.Application;

/// <summary>
/// The portal reference and the internal review of an audit (SRS FR-REV-01 to 03). The auditor or
/// Operations send it after fieldwork. Any Reviewer may decide, except one who carried out the audit.
/// </summary>
public sealed class ReviewService(
    IAuditRepository audits,
    IVisitRepository visits,
    IReviewRepository reviews,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    VisitReader visitReader,
    SchedulingAccess access,
    IAuditorRoster roster,
    IUserLookup users,
    IFileStore files,
    IValidator<SendReviewRequest> sendValidator,
    IAuditTrail audit)
{
    private const string EntityType = "Audit";
    private const string FileField = "file";
    private const string SomeoneWhoLeft = "Someone who has left";

    public async Task<Result<ReviewListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Review.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var all = await reviews.ListAsync(cancellationToken);
        var found = (await audits.FindManyAsync([.. all.Select(r => r.AuditId)], cancellationToken)).ToDictionary(a => a.Id);
        var names = await reader.NamesAsync([.. found.Values], [.. found.Values.Select(a => a.AuditorId).OfType<Guid>()], cancellationToken);
        var people = await users.GetNamesAsync([.. all.Select(r => r.ReviewerId).Distinct()], cancellationToken);
        var byAudit = (await visits.ListAsync(cancellationToken)).ToDictionary(v => v.AuditId);
        var radius = await visitReader.RadiusAsync(cancellationToken);
        return new ReviewListResponse(
            [
                .. all.Select(r => (Review: r, Audit: found[r.AuditId])).Select(x => new ReviewLine(
                    x.Audit.Id, x.Audit.Number, names.Company(x.Audit), names.Facility(x.Audit), names.Scheme(x.Audit),
                    x.Audit.AuditorId is { } id ? names.Auditor(id).Name : string.Empty,
                    x.Review.SentAt, people.GetValueOrDefault(x.Review.ReviewerId, SomeoneWhoLeft),
                    VisitReader.StateOf(byAudit.GetValueOrDefault(x.Audit.Id), radius), x.Review.TimesReturned, x.Review.Status.ToString())),
            ],
            radius);
    }

    /// <summary>For the office, and for the auditor who has the audit.</summary>
    public async Task<Result<AuditReviewDetail>> GetAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        return loaded.IsFailure ? loaded.Error! : await ToDetailAsync(loaded.Value, cancellationToken);
    }

    public async Task<Result<AuditReviewDetail>> SaveReferenceAsync(Guid auditId, PortalReferenceRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var found = loaded.Value.Audit;
        if (!loaded.Value.Works)
        {
            return SchedulingErrors.NotAllowed;
        }

        if (!found.AwaitsSubmission)
        {
            return SchedulingErrors.NotAfterFieldwork;
        }

        if (await reviews.FindPortalAsync(auditId, cancellationToken) is { } record)
        {
            record.Update(request.Reference!, request.Link!, access.UserId, access.Now);
        }
        else
        {
            reviews.Add(new PortalRecord(auditId, request.Reference!, request.Link!, access.UserId, access.Now));
        }

        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, found.Number, found.Id, $"Portal reference saved: {request.Reference!.Trim()}."), cancellationToken);
        return await ToDetailAsync(loaded.Value, cancellationToken);
    }

    public async Task<Result<AuditReviewDetail>> SendAsync(Guid auditId, SendReviewRequest request, UploadFile? draft, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var found = loaded.Value.Audit;
        if (!loaded.Value.Works)
        {
            return SchedulingErrors.NotAllowed;
        }

        var valid = await sendValidator.ValidateAsync(request, cancellationToken);
        if (!valid.IsValid)
        {
            return Error.Validation(
                "request.invalid",
                "Some fields need your attention.",
                valid.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        if (draft is not null && UploadRules.Check(draft, FileField) is { } badFile)
        {
            return badFile;
        }

        if (!found.AwaitsSubmission)
        {
            return SchedulingErrors.NotAfterFieldwork;
        }

        if ((await reader.NamesAsync([found], [], cancellationToken)).ReviewNeeded(found) is false)
        {
            return SchedulingErrors.ReviewNotNeeded;
        }

        if (await reviews.FindPortalAsync(auditId, cancellationToken) is null)
        {
            return SchedulingErrors.NoPortalReference;
        }

        if ((await ReviewersAsync(found, cancellationToken)).FirstOrDefault(r => r.Id == request.ReviewerId) is not { } reviewer)
        {
            return SchedulingErrors.Field("reviews.reviewer", "reviewerId", "Choose a Reviewer who did not carry out this audit.");
        }

        var stored = draft is null ? null : await files.SaveAsync(draft.Content, draft.FileName, draft.ContentType, cancellationToken);
        var submission = new ReviewSubmission(reviewer.Id, request.Note, stored?.Id, stored?.FileName);
        var review = await reviews.FindAsync(auditId, cancellationToken);
        var sent = review is null || review.SendAgain(submission, access.UserId, access.Now);
        if (review is null)
        {
            reviews.Add(new AuditReview(auditId, submission, access.UserId, access.Now));
        }

        if (!sent || !found.SendForReview(reviewer.Name, access.Now) || !await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, found.Number, found.Id, $"Sent to {reviewer.Name} for internal review."), cancellationToken);
        return await ToDetailAsync(loaded.Value, cancellationToken);
    }

    public async Task<Result<AuditReviewDetail>> ApproveAsync(Guid auditId, ApproveReviewRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadForDecisionAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        if (!Enumerable.Range(0, AuditReview.QualityChecks.Count).All((request.Checks ?? []).Contains))
        {
            return SchedulingErrors.Field("reviews.checks", "checks", "Tick every quality check before approving.");
        }

        var (reading, review) = loaded.Value;
        if (!review.Approve(request.Comments, access.UserId, access.Now))
        {
            return SchedulingErrors.NotInReview;
        }

        var found = reading.Audit;
        found.RecordReviewApproval(review.Comments, access.Now);
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(new AuditRecord("Approve", EntityType, found.Number, found.Id, "Internal review approved.", review.Comments), cancellationToken);
        return await ToDetailAsync(reading, cancellationToken);
    }

    public async Task<Result<AuditReviewDetail>> ReturnAsync(Guid auditId, ReasonRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadForDecisionAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (reading, review) = loaded.Value;
        var found = reading.Audit;
        var reason = request.Reason!.Trim();
        if (!review.Return(reason, access.UserId, access.Now) || !found.ReturnFromReview(reason, access.Now))
        {
            return SchedulingErrors.NotInReview;
        }

        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(new AuditRecord("Update", EntityType, found.Number, found.Id, "Returned from internal review.", reason), cancellationToken);
        return await ToDetailAsync(reading, cancellationToken);
    }

    public async Task<Result<StoredFileContent>> OpenDraftAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        return await reviews.FindAsync(auditId, cancellationToken) is { DraftFileId: { } fileId }
            && await files.OpenAsync(fileId, cancellationToken) is { } content
                ? content
                : SchedulingErrors.DraftNotFound;
    }

    /// <summary>An audit, and what ties the signed-in user to it.</summary>
    /// <param name="Mine">They are its auditor.</param>
    /// <param name="Works">They keep its portal record and send it for review: its auditor, or Operations.</param>
    private sealed record Reading(Audit Audit, bool Mine, bool Works, bool Reviews);

    private async Task<Result<Reading>> LoadAsync(Guid auditId, CancellationToken cancellationToken)
    {
        if (await audits.FindAsync(auditId, cancellationToken) is not { } found)
        {
            return SchedulingErrors.AuditNotFound;
        }

        // A Reviewer can be an auditor as well, so this is asked of everyone.
        var mine = found.AuditorId is { } auditorId && (await roster.FindByUserAsync(access.UserId, cancellationToken))?.Id == auditorId;
        if (!mine && !await access.MayAsync(Permissions.Review.Read, cancellationToken))
        {
            // Someone else's audit does not exist for an auditor.
            return SchedulingErrors.AuditNotFound;
        }

        return new Reading(
            found,
            mine,
            mine || await access.MayAsync(Permissions.Portal.Update, cancellationToken),
            await access.MayAsync(Permissions.Review.Approve, cancellationToken));
    }

    private async Task<Result<(Reading Reading, AuditReview Review)>> LoadForDecisionAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        if (!loaded.Value.Reviews)
        {
            return SchedulingErrors.NotAllowed;
        }

        if (loaded.Value.Mine)
        {
            return SchedulingErrors.OwnAudit;
        }

        return loaded.Value.Audit.Status == AuditStatus.UnderReview && await reviews.FindAsync(auditId, cancellationToken) is { } review
            ? (loaded.Value, review)
            : SchedulingErrors.NotInReview;
    }

    /// <summary>Active Reviewers, without the one who carried out the audit (SRS FR-REV-03).</summary>
    private async Task<IReadOnlyList<ReviewerOption>> ReviewersAsync(Audit found, CancellationToken cancellationToken)
    {
        var options = new List<ReviewerOption>();
        foreach (var user in await users.ListActiveInRoleAsync(RoleNames.Reviewer, cancellationToken))
        {
            if ((await roster.FindByUserAsync(user.Id, cancellationToken))?.Id is not { } auditorId || auditorId != found.AuditorId)
            {
                options.Add(new ReviewerOption(user.Id, user.FullName));
            }
        }

        return options;
    }

    private async Task<AuditReviewDetail> ToDetailAsync(Reading reading, CancellationToken cancellationToken)
    {
        var found = reading.Audit;
        var names = await reader.NamesAsync([found], [], cancellationToken);
        var portal = await reviews.FindPortalAsync(found.Id, cancellationToken);
        var review = await reviews.FindAsync(found.Id, cancellationToken);
        var visit = await visits.FindForAuditAsync(found.Id, cancellationToken);
        var people = review is null
            ? new Dictionary<Guid, string>()
            : await users.GetNamesAsync([.. new[] { review.ReviewerId, review.SentBy }.Distinct()], cancellationToken);

        var needed = names.ReviewNeeded(found);
        var edits = reading.Works && found.AwaitsSubmission;
        var sends = edits && needed && portal is not null;
        var waits = reading.Reviews && found.Status == AuditStatus.UnderReview && review?.Status == ReviewStatus.InReview;
        var scheme = names.SchemeOf(found);
        return new AuditReviewDetail(
            found.Id,
            needed,
            new AuditPortal(scheme?.PortalName ?? found.SchemeCode, scheme?.PortalUrl ?? string.Empty, portal?.Reference, portal?.Link),
            review is null
                ? null
                : new ReviewView(
                    review.Status.ToString(), review.SentAt, people.GetValueOrDefault(review.SentBy, SomeoneWhoLeft),
                    people.GetValueOrDefault(review.ReviewerId, SomeoneWhoLeft), review.Note, review.DraftFileName,
                    review.TimesReturned, review.Comments, review.DecidedAt),
            AuditReview.QualityChecks,
            visit is not null && visit.IsOutside(await visitReader.RadiusAsync(cancellationToken)) ? visit.DistanceMetres : null,
            visit is { Manual: true } ? visit.ManualReason : null,
            sends ? await ReviewersAsync(found, cancellationToken) : [],
            new ReviewRights(edits, sends, waits && !reading.Mine, waits && reading.Mine));
    }
}
