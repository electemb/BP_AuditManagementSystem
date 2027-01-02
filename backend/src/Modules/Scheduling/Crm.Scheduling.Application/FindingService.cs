using Crm.Identity.Contracts;
using Crm.Portals.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>
/// The findings of released audits, and the closing of the audit once none is left (SRS FR-NC-01, FR-NC-04, FR-CAP-03).
/// Facilities answer on the portal. The auditor of the audit and Operations copy the status from there; only Operations close the audit.
/// </summary>
public sealed class FindingService(
    IAuditRepository audits,
    IFindingRepository findings,
    IPortalRepository portals,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    SchedulingAccess access,
    PortalGate gate,
    IAuditTrail audit)
{
    private const string EntityType = "Finding";
    private const string AuditType = "Audit";
    private const string FindingSeries = "FD";

    public async Task<Result<FindingListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var view = await access.PortalViewAsync(cancellationToken);
        if (view == PortalView.None)
        {
            return SchedulingErrors.NotAllowed;
        }

        var released = (await audits.ListAsync(null, cancellationToken)).Where(a => a.IsReleased && view.Sees(a)).ToDictionary(a => a.Id);
        var office = await access.MayAsync(Permissions.Portal.Update, cancellationToken);
        var names = await reader.NamesAsync([.. released.Values], [], cancellationToken);
        var links = (await portals.ListAsync(cancellationToken)).ToDictionary(r => r.AuditId, r => r.Link);
        return new FindingListResponse(
            [
                .. (await findings.ListAsync(cancellationToken)).Where(f => released.ContainsKey(f.AuditId))
                    .Select(f => ToLine(f, released[f.AuditId], links.GetValueOrDefault(f.AuditId, string.Empty), names, office)),
            ],
            office && await access.MayAsync(Permissions.Portal.Create, cancellationToken)
                ? [.. released.Values.Where(a => a.CanClose).Select(a => new FindingAuditOption(a.Id, a.Number, names.Company(a), names.Facility(a)))]
                : [],
            office,
            access.Today);
    }

    public async Task<Result<AuditFindings>> GetAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        return loaded.IsFailure ? loaded.Error! : await ToAuditAsync(loaded.Value, cancellationToken);
    }

    public async Task<Result<AuditFindings>> AddAsync(Guid auditId, FindingRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadToChangeAsync(auditId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var reading = loaded.Value;
        if (Check(request, reading, null) is { } problem)
        {
            return problem;
        }

        var known = await findings.ListForAuditAsync(auditId, cancellationToken);
        if (known.Any(f => SameReference(f, request)))
        {
            return DuplicateReference();
        }

        var finding = new Finding(
            auditId, Finding.NumberFor(await audits.NextNumberAsync(FindingSeries, 0, cancellationToken)), ToContent(request), access.Today, access.UserId, access.Now);
        findings.Add(finding);
        reading.Audit.OpenFindings(access.Now);
        return await SaveAsync(reading, "Create", finding, $"Finding {finding.Reference} added to {reading.Audit.Number}: {finding.Severity}, due {finding.DueOn:dd MMM yyyy}.", cancellationToken);
    }

    public async Task<Result<AuditFindings>> ChangeAsync(Guid id, FindingRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadFindingAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (reading, finding) = loaded.Value;
        if (Check(request, reading, finding) is { } problem)
        {
            return problem;
        }

        if ((await findings.ListForAuditAsync(finding.AuditId, cancellationToken)).Any(f => f.Id != id && SameReference(f, request)))
        {
            return DuplicateReference();
        }

        finding.Change(ToContent(request), access.UserId, access.Now);
        return await SaveAsync(reading, "Update", finding, $"Finding {finding.Reference} changed: {finding.Severity}, due {finding.DueOn:dd MMM yyyy}.", cancellationToken);
    }

    public async Task<Result<AuditFindings>> MoveAsync(Guid id, FindingStatusRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadFindingAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var (reading, finding) = loaded.Value;
        var status = Enum.Parse<FindingStatus>(request.Status!);
        return finding.MoveTo(status, access.Today, access.UserId, access.Now)
            ? await SaveAsync(reading, "Update", finding, $"Finding {finding.Reference} marked as {(status == FindingStatus.Open ? "open again" : status.ToString().ToLowerInvariant())}.", cancellationToken)
            : SchedulingErrors.FindingMoved;
    }

    /// <summary>Marks several findings as closed, because the portal shows them so. Any that are closed already are left alone.</summary>
    public async Task<Result<FindingsDoneResponse>> CloseManyAsync(FindingIdsRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadManyAsync(request, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var closed = loaded.Value.Where(f => f.MoveTo(FindingStatus.Closed, access.Today, access.UserId, access.Now)).ToList();
        foreach (var auditId in closed.Select(f => f.AuditId).Distinct())
        {
            (await portals.FindAsync(auditId, cancellationToken))?.Mark();
        }

        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        foreach (var finding in closed)
        {
            await audit.WriteAsync(new AuditRecord("Update", EntityType, finding.Number, finding.Id, $"Finding {finding.Reference} marked as closed."), cancellationToken);
        }

        return new FindingsDoneResponse(closed.Count);
    }

    /// <summary>Asks the facilities to answer. Nothing is sent from here yet, so the request is kept in the audit log.</summary>
    public async Task<Result<FindingsDoneResponse>> RemindAsync(FindingIdsRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadManyAsync(request, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var open = loaded.Value.Where(f => f.Status != FindingStatus.Closed).ToList();
        foreach (var finding in open)
        {
            await audit.WriteAsync(
                new AuditRecord("Update", EntityType, finding.Number, finding.Id, $"Reminder queued for the facility about finding {finding.Reference}."), cancellationToken);
        }

        return new FindingsDoneResponse(open.Count);
    }

    /// <summary>Ends an audit whose report is released and whose findings are all closed.</summary>
    public async Task<Result<AuditFindings>> CloseAuditAsync(Guid auditId, CancellationToken cancellationToken)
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

        var reading = loaded.Value;
        var known = await findings.ListForAuditAsync(auditId, cancellationToken);
        if (known.Any(f => f.Status != FindingStatus.Closed))
        {
            return SchedulingErrors.FindingsStillOpen;
        }

        if (!reading.Audit.Close(known.Count == 0 ? "No findings" : "All findings closed", access.Now))
        {
            return SchedulingErrors.NotReadyToClose;
        }

        reading.Record.Mark();
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(new AuditRecord("Update", AuditType, reading.Audit.Number, auditId, "Audit closed."), cancellationToken);
        return await ToAuditAsync(reading, cancellationToken);
    }

    private sealed record Reading(Audit Audit, PortalRecord Record, AuditNames Names, bool Office, bool Mine)
    {
        public SchemeSummary? Scheme => Names.SchemeOf(Audit);

        public bool Works => (Office || Mine) && Audit.CanClose;
    }

    private async Task<Result<Reading>> LoadAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var opened = await gate.OpenAsync(auditId, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error!;
        }

        var (found, mine) = opened.Value;
        if (await portals.FindAsync(auditId, cancellationToken) is not { } record)
        {
            return SchedulingErrors.NoPortalReference;
        }

        return new Reading(
            found, record, await reader.NamesAsync([found], [], cancellationToken), await access.MayAsync(Permissions.Portal.Update, cancellationToken), mine);
    }

    private async Task<Result<Reading>> LoadToChangeAsync(Guid auditId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(auditId, cancellationToken);
        if (loaded.IsFailure || loaded.Value.Works)
        {
            return loaded;
        }

        return loaded.Value is { Office: false, Mine: false } ? SchedulingErrors.NotAllowed : SchedulingErrors.NotForFindings;
    }

    private async Task<Result<(Reading Reading, Finding Finding)>> LoadFindingAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await findings.FindAsync(id, cancellationToken) is not { } finding)
        {
            return SchedulingErrors.FindingNotFound;
        }

        var loaded = await LoadToChangeAsync(finding.AuditId, cancellationToken);
        if (loaded.IsFailure)
        {
            // A finding of someone else's audit does not exist for an auditor.
            return loaded.Error == SchedulingErrors.AuditNotFound ? SchedulingErrors.FindingNotFound : loaded.Error!;
        }

        return (loaded.Value, finding);
    }

    private async Task<Result<IReadOnlyList<Finding>>> LoadManyAsync(FindingIdsRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Portal.Update, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var found = await findings.FindManyAsync([.. request.Ids!.Distinct()], cancellationToken);
        var open = (await audits.FindManyAsync([.. found.Select(f => f.AuditId).Distinct()], cancellationToken)).Where(a => a.CanClose).Select(a => a.Id).ToHashSet();
        return Result<IReadOnlyList<Finding>>.Success([.. found.Where(f => open.Contains(f.AuditId))]);
    }

    private static Error? Check(FindingRequest request, Reading reading, Finding? finding)
    {
        // A severity taken off the scheme later stays on the findings that have it.
        if (request.Severity != finding?.Severity && reading.Scheme?.Severities.Any(s => s.Name == request.Severity) != true)
        {
            return SchedulingErrors.Field("findings.severity", nameof(request.Severity), "Choose a severity of this scheme.");
        }

        return request.DueOn < reading.Record.PublishedOn
            ? SchedulingErrors.Field("findings.before_report", nameof(request.DueOn), "The due date cannot be before the report was published.")
            : null;
    }

    private static bool SameReference(Finding finding, FindingRequest request) =>
        string.Equals(finding.Reference, request.Reference!.Trim(), StringComparison.OrdinalIgnoreCase);

    private static Error DuplicateReference() =>
        SchedulingErrors.Field("findings.duplicate", nameof(FindingRequest.Reference), "This audit already has a finding with this reference.");

    private static FindingContent ToContent(FindingRequest request) => new(request.Reference!, request.Title!, request.Severity!, request.DueOn!.Value);

    private async Task<Result<AuditFindings>> SaveAsync(Reading reading, string action, Finding finding, string summary, CancellationToken cancellationToken)
    {
        reading.Record.Mark();
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(new AuditRecord(action, EntityType, finding.Number, finding.Id, summary), cancellationToken);
        return await ToAuditAsync(reading, cancellationToken);
    }

    private FindingLine ToLine(Finding finding, Audit found, string link, AuditNames names, bool works) => new(
        finding.Id, finding.Number, found.Id, found.Number, names.Company(found), names.Facility(found), names.Scheme(found), finding.Reference, link,
        finding.Title, finding.Severity, finding.RaisedOn, finding.DueOn, finding.Status.ToString(), finding.IsOverdue(access.Today), finding.ClosedOn,
        works && found.CanClose);

    private async Task<AuditFindings> ToAuditAsync(Reading reading, CancellationToken cancellationToken)
    {
        var (found, record) = (reading.Audit, reading.Record);
        var known = await findings.ListForAuditAsync(found.Id, cancellationToken);
        var next = known.Count + 1;
        while (known.Any(f => f.Reference == $"{record.Reference}/{next}"))
        {
            next++;
        }

        return new AuditFindings(
            found.Id, found.Number, reading.Names.Scheme(found), reading.Scheme?.PortalName ?? found.SchemeCode, found.IsReleased, $"{record.Reference}/{next}", record.PublishedOn,
            [.. (reading.Scheme?.Severities ?? []).Select(s => new SeverityOption(s.Name, s.Days))],
            [.. known.Select(f => ToLine(f, found, record.Link, reading.Names, reading.Works))],
            new FindingRights(reading.Works, reading.Office && found.CanClose),
            access.Today);
    }
}
