namespace Crm.Clients.Contracts;

/// <summary>One row of the research list.</summary>
/// <param name="ChecksDone">Empty for someone who may see only the result.</param>
/// <param name="Risk">Pending, Low, Medium or High. Empty for someone who may see only the result.</param>
/// <param name="Status">Open, AwaitingApproval, Go, GoWithConditions or NoGo.</param>
/// <param name="IsOlderThanAllowed">Decided more than 12 months ago, so it must be redone before a new audit.</param>
public sealed record ResearchListItem(
    Guid Id,
    string Number,
    Guid EnrollmentId,
    string EnrollmentNumber,
    Guid CompanyId,
    string CompanyName,
    string SchemeName,
    int? ChecksDone,
    int ChecksTotal,
    string? Risk,
    string Status,
    DateOnly? DecidedOn,
    bool IsOlderThanAllowed);

/// <param name="Category">LitigationSearch, PollutionBoardNotices, MediaAndNgoReports, PreviousAuditResults, SanctionsAndBlacklist or AuditorConflicts.</param>
/// <param name="Severity">None, Low, Medium or High. Empty until the check is recorded.</param>
public sealed record ResearchCheckResponse(
    string Category,
    string Label,
    string? Source,
    DateOnly? CheckedOn,
    string? Finding,
    string? Severity,
    string? CheckedByName,
    string? FileName);

/// <param name="Decision">Go, GoWithConditions or NoGo: the decision made, or the one proposed to the Reviewer.</param>
/// <param name="CanEdit">The signed-in user may record checks and the decision now.</param>
/// <param name="CanApprove">The signed-in user may decide or return this file as its Reviewer now.</param>
public sealed record ResearchResponse(
    ResearchListItem Summary,
    string CompanyLegalName,
    string FacilityName,
    bool EnrollmentOnHold,
    IReadOnlyList<ResearchCheckResponse> Checks,
    string? Decision,
    string? Conditions,
    string? Reason,
    string? RecordedByName,
    string? ApprovedByName,
    string? ReturnReason,
    bool CanEdit,
    bool CanApprove);

/// <param name="Decision">Go, GoWithConditions or NoGo.</param>
/// <param name="Conditions">Needed for Go with conditions.</param>
/// <param name="Reason">Needed for No-go.</param>
public sealed record ResearchDecisionRequest(string Decision, string? Conditions, string? Reason);

/// <summary>The research on an enrollment, as shown on the enrollment itself.</summary>
/// <param name="Status">Open, AwaitingApproval, Go, GoWithConditions or NoGo.</param>
/// <param name="CanOpen">The signed-in user may read the findings, not only the result.</param>
public sealed record EnrollmentResearch(Guid Id, string Status, bool CanOpen);

/// <summary>The quotation made for an enrollment, for those who may read quotations.</summary>
/// <param name="Status">Draft, Sent, Negotiation, Accepted, Rejected or Expired.</param>
public sealed record EnrollmentQuotation(Guid Id, string Number, string Status);
