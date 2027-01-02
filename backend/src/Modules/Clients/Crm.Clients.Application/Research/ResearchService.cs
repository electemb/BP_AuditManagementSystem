using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Research;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Research;

/// <summary>What arrives when a check is recorded. The supporting document is optional.</summary>
public sealed record CheckUpload(string? Source, DateOnly? CheckedOn, string? Severity, string? Finding, KycUploadFile? File);

/// <summary>
/// Client research: six checks on every enrollment, a risk rating, and the Go / No-go decision
/// that approves or closes the enrollment (SRS FR-RES-01 to 05).
/// </summary>
public sealed class ResearchService(
    IResearchRepository research,
    IEnrollmentRepository enrollments,
    ICompanyRepository companies,
    IFacilityRepository facilities,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    ISchemeDirectory schemes,
    IFileStore files,
    IAuditTrail audit)
{
    private const string EntityType = "Client research";
    private static readonly string[] AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png"];

    private static readonly Dictionary<ResearchCategory, string> Labels = new()
    {
        [ResearchCategory.LitigationSearch] = "Litigation search",
        [ResearchCategory.PollutionBoardNotices] = "Pollution board notices and complaints",
        [ResearchCategory.MediaAndNgoReports] = "Media and NGO reports",
        [ResearchCategory.PreviousAuditResults] = "Previous audit results",
        [ResearchCategory.SanctionsAndBlacklist] = "Sanctions and blacklist check",
        [ResearchCategory.AuditorConflicts] = "Known auditor conflicts of interest",
    };

    /// <summary>Open, AwaitingApproval, or the decision once it is final.</summary>
    internal static string StatusOf(ResearchFile file) =>
        file.Status == ResearchStatus.Decided && file.Decision is { } decision ? decision.ToString() : file.Status.ToString();

    public async Task<IReadOnlyList<ResearchListItem>> ListAsync(CancellationToken cancellationToken)
    {
        var view = await access.ResearchViewAsync(cancellationToken);
        if (view == ResearchView.None)
        {
            return [];
        }

        var items = await research.ListAsync(cancellationToken);
        var applications = (await enrollments.FindManyAsync([.. items.Select(f => f.EnrollmentId)], cancellationToken))
            .ToDictionary(e => e.Id);
        var companyNames = await companies.GetTradeNamesAsync([.. items.Select(f => f.CompanyId).Distinct()], cancellationToken);
        var schemeNames = await SchemeNamesAsync(cancellationToken);
        var today = access.Today;
        return
        [
            .. items.Where(f => applications.ContainsKey(f.EnrollmentId)).Select(f => ToListItem(
                f, applications[f.EnrollmentId], companyNames.GetValueOrDefault(f.CompanyId, string.Empty), schemeNames,
                view == ResearchView.Findings, today)),
        ];
    }

    public async Task<Result<ResearchResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await access.ResearchViewAsync(cancellationToken) != ResearchView.Findings)
        {
            return ClientsErrors.ResearchFindingsNotAllowed;
        }

        var file = await research.FindAsync(id, cancellationToken);
        return file is null ? ClientsErrors.ResearchNotFound : await ToResponseAsync(file, cancellationToken);
    }

    /// <summary>Opens the research file of a submitted enrollment and moves it to Under research.</summary>
    public async Task<Result<ResearchResponse>> StartAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var enrollment = await enrollments.FindAsync(enrollmentId, cancellationToken);
        if (enrollment is null)
        {
            return ClientsErrors.EnrollmentNotFound;
        }

        if (enrollment.Status == EnrollmentStatus.OnHold)
        {
            return ClientsErrors.ResearchOnHold;
        }

        if (!enrollment.StartResearch(access.UserId, access.Now))
        {
            return ClientsErrors.ResearchCannotStart;
        }

        var file = ResearchFile.Start(enrollment.Number, enrollment.Id, enrollment.CompanyId, access.UserId, access.Now);
        research.Add(file);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Create", EntityType, file.Number, file.Id, "Research started."), cancellationToken);
        return await ToResponseAsync(file, cancellationToken);
    }

    public async Task<Result<ResearchResponse>> RecordCheckAsync(Guid id, string category, CheckUpload upload, CancellationToken cancellationToken)
    {
        var file = await research.FindAsync(id, cancellationToken);
        if (file is null || !Rules.IsName<ResearchCategory>(category))
        {
            return ClientsErrors.ResearchNotFound;
        }

        if (file.Status != ResearchStatus.Open)
        {
            return ClientsErrors.ResearchNotOpen;
        }

        if (await IsOnHoldAsync(file, cancellationToken))
        {
            return ClientsErrors.ResearchOnHold;
        }

        if (Validate(upload) is { } invalid)
        {
            return invalid;
        }

        var check = file.CheckFor(Enum.Parse<ResearchCategory>(category));
        var replacedFileId = upload.File is null ? null : check.FileId;
        CheckFile? stored = null;
        if (upload.File is { } incoming)
        {
            var saved = await files.SaveAsync(incoming.Content, incoming.FileName, incoming.ContentType, cancellationToken);
            stored = new CheckFile(saved.Id, saved.FileName);
        }

        var details = new CheckDetails(upload.Source!, upload.CheckedOn!.Value, upload.Finding!, Enum.Parse<Severity>(upload.Severity!));
        file.RecordCheck(check.Category, details, stored, access.UserId, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (replacedFileId is { } old)
        {
            await files.DeleteAsync(old, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, file.Number, file.Id, $"{Labels[check.Category]} recorded: {details.Severity}."),
            cancellationToken);
        return await ToResponseAsync(file, cancellationToken);
    }

    /// <summary>The supporting document of a check, for those who may read the findings.</summary>
    public async Task<Result<StoredFileContent>> OpenCheckFileAsync(Guid id, string category, CancellationToken cancellationToken)
    {
        if (await access.ResearchViewAsync(cancellationToken) != ResearchView.Findings)
        {
            return ClientsErrors.ResearchFindingsNotAllowed;
        }

        var file = await research.FindAsync(id, cancellationToken);
        if (file is null || !Rules.IsName<ResearchCategory>(category))
        {
            return ClientsErrors.ResearchNotFound;
        }

        var check = file.CheckFor(Enum.Parse<ResearchCategory>(category));
        var content = check.FileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return ClientsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", EntityType, file.Number, file.Id, $"Opened {check.FileName} ({Labels[check.Category]})."),
            cancellationToken);
        return content;
    }

    /// <summary>
    /// Operations records the decision on open research; a Reviewer decides research that is
    /// waiting for approval. A final decision approves or rejects the enrollment and sets the
    /// client's risk rating.
    /// </summary>
    public async Task<Result<ResearchResponse>> DecideAsync(Guid id, ResearchDecisionRequest request, CancellationToken cancellationToken)
    {
        var file = await research.FindAsync(id, cancellationToken);
        if (file is null)
        {
            return ClientsErrors.ResearchNotFound;
        }

        var enrollment = await enrollments.FindAsync(file.EnrollmentId, cancellationToken)
            ?? throw new InvalidOperationException($"Research {file.Number} has no enrollment.");
        if (enrollment.Status == EnrollmentStatus.OnHold)
        {
            return ClientsErrors.ResearchOnHold;
        }

        var decision = Enum.Parse<ResearchDecision>(request.Decision);
        DecisionOutcome outcome;
        switch (file.Status)
        {
            case ResearchStatus.Open:
                if (await access.ScopeAsync(Permissions.Research.Update, cancellationToken) is null)
                {
                    return ClientsErrors.ResearchDecisionNotAllowed;
                }

                if (!file.AllChecksDone)
                {
                    return ClientsErrors.ResearchChecksIncomplete;
                }

                outcome = file.Decide(decision, request.Conditions, request.Reason, access.UserId, access.Today, access.Now);
                break;
            case ResearchStatus.AwaitingApproval:
                if (await access.ScopeAsync(Permissions.Research.Approve, cancellationToken) is null)
                {
                    return ClientsErrors.ResearchNeedsReviewer;
                }

                outcome = file.Approve(decision, request.Conditions, request.Reason, access.UserId, access.Today, access.Now);
                break;
            default:
                return ClientsErrors.ResearchAlreadyDecided;
        }

        if (outcome == DecisionOutcome.Final)
        {
            var company = await companies.FindAsync(file.CompanyId, cancellationToken)
                ?? throw new InvalidOperationException($"Research {file.Number} has no company.");
            if (!enrollment.Decide(decision != ResearchDecision.NoGo, file.Reason, access.UserId, access.Now))
            {
                return ClientsErrors.ResearchCannotStart;
            }

            company.RecordRisk(file.Risk, access.Now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            outcome == DecisionOutcome.Final
                ? new AuditRecord("Approve", EntityType, file.Number, file.Id, $"Research decision: {DecisionLabel(decision)}.", file.Reason ?? file.Conditions)
                : new AuditRecord("Update", EntityType, file.Number, file.Id, $"Sent to the Reviewer with the proposal {DecisionLabel(decision)}.", file.Reason ?? file.Conditions),
            cancellationToken);
        return await ToResponseAsync(file, cancellationToken);
    }

    /// <summary>The Reviewer sends the research back to Operations with what needs more work.</summary>
    public async Task<Result<ResearchResponse>> ReturnAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        var file = await research.FindAsync(id, cancellationToken);
        if (file is null)
        {
            return ClientsErrors.ResearchNotFound;
        }

        if (!file.Return(request.Reason, access.Now))
        {
            return ClientsErrors.ResearchNotAwaitingApproval;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, file.Number, file.Id, "Returned to Operations.", request.Reason.Trim()), cancellationToken);
        return await ToResponseAsync(file, cancellationToken);
    }

    private static string DecisionLabel(ResearchDecision decision) => decision switch
    {
        ResearchDecision.Go => "Go",
        ResearchDecision.GoWithConditions => "Go with conditions",
        _ => "No-go",
    };

    private static ResearchListItem ToListItem(
        ResearchFile file, Enrollment enrollment, string companyName, IReadOnlyDictionary<string, string> schemeNames, bool withFindings,
        DateOnly today) => new(
        file.Id, file.Number, file.EnrollmentId, enrollment.Number, file.CompanyId, companyName,
        schemeNames.GetValueOrDefault(enrollment.SchemeCode, enrollment.SchemeCode),
        withFindings ? file.ChecksDone : null, file.Checks.Count, withFindings ? file.Risk.ToString() : null,
        StatusOf(file), file.DecidedOn, file.IsOlderThanAllowed(today));

    private Error? Validate(CheckUpload upload)
    {
        Dictionary<string, string[]> errors = [];
        var source = upload.Source?.Trim() ?? string.Empty;
        if (source.Length is 0 or > ResearchFile.SourceMaxLength)
        {
            errors["source"] = ["Enter the source: a web address or a document name."];
        }

        if (upload.CheckedOn is not { } checkedOn)
        {
            errors["checkedOn"] = ["Enter the date checked."];
        }
        else if (checkedOn > access.Today)
        {
            errors["checkedOn"] = ["The date checked cannot be in the future."];
        }

        if (!Rules.IsName<Severity>(upload.Severity))
        {
            errors["severity"] = ["Choose a severity."];
        }

        var finding = upload.Finding?.Trim() ?? string.Empty;
        if (finding.Length is 0 or > ResearchFile.TextMaxLength)
        {
            errors["finding"] = ["Say what you found. Write Nothing found if that is the case."];
        }

        if (upload.File is { } file)
        {
            if (file.Size is 0 or > KycService.MaxFileBytes)
            {
                errors["file"] = ["The file must be 10 MB or smaller, and not empty."];
            }
            else if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
            {
                errors["file"] = ["Upload a PDF, JPG or PNG file."];
            }
        }

        return errors.Count == 0 ? null : Error.Validation("research.check_invalid", "Check the marked fields.", errors);
    }

    private async Task<bool> IsOnHoldAsync(ResearchFile file, CancellationToken cancellationToken) =>
        (await enrollments.FindManyAsync([file.EnrollmentId], cancellationToken)).SingleOrDefault()?.Status == EnrollmentStatus.OnHold;

    private async Task<IReadOnlyDictionary<string, string>> SchemeNamesAsync(CancellationToken cancellationToken) =>
        (await schemes.ListAsync(cancellationToken)).ToDictionary(s => s.Code, s => s.Name, StringComparer.OrdinalIgnoreCase);

    private async Task<ResearchResponse> ToResponseAsync(ResearchFile file, CancellationToken cancellationToken)
    {
        var enrollment = (await enrollments.FindManyAsync([file.EnrollmentId], cancellationToken)).SingleOrDefault()
            ?? throw new InvalidOperationException($"Research {file.Number} has no enrollment.");
        var company = await companies.FindAsync(file.CompanyId, cancellationToken)
            ?? throw new InvalidOperationException($"Research {file.Number} has no company.");
        var facilityNames = await facilities.GetNamesAsync([enrollment.FacilityId], cancellationToken);
        Guid[] ids =
        [
            .. file.Checks.Select(c => c.CheckedBy).Append(file.RecordedBy).Append(file.ApprovedBy)
                .Where(g => g.HasValue).Select(g => g!.Value).Distinct(),
        ];
        var names = await users.GetNamesAsync(ids, cancellationToken);
        var onHold = enrollment.Status == EnrollmentStatus.OnHold;
        return new ResearchResponse(
            ToListItem(file, enrollment, company.TradeName, await SchemeNamesAsync(cancellationToken), true, access.Today),
            company.LegalName,
            facilityNames.GetValueOrDefault(enrollment.FacilityId, string.Empty),
            onHold,
            [
                .. file.Checks.OrderBy(c => c.Category).Select(c => new ResearchCheckResponse(
                    c.Category.ToString(), Labels[c.Category], c.Source, c.CheckedOn, c.Finding, c.Severity?.ToString(),
                    c.CheckedBy is { } by ? names.GetValueOrDefault(by) : null, c.FileName)),
            ],
            file.Decision?.ToString(),
            file.Conditions,
            file.Reason,
            file.RecordedBy is { } recorder ? names.GetValueOrDefault(recorder) : null,
            file.ApprovedBy is { } approver ? names.GetValueOrDefault(approver) : null,
            file.ReturnReason,
            !onHold && file.Status == ResearchStatus.Open
                && await access.ScopeAsync(Permissions.Research.Update, cancellationToken) is not null,
            !onHold && file.Status == ResearchStatus.AwaitingApproval
                && await access.ScopeAsync(Permissions.Research.Approve, cancellationToken) is not null);
    }
}
