namespace Crm.Scheduling.Contracts;

/// <summary>One audit on the internal review list.</summary>
/// <param name="Visit">How the arrival was recorded: Manual, Outside, Within or NoPin.</param>
/// <param name="Status">InReview, Returned or Approved.</param>
public sealed record ReviewLine(
    Guid AuditId,
    string Number,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string AuditorName,
    DateTimeOffset SentAt,
    string ReviewerName,
    string Visit,
    int TimesReturned,
    string Status);

public sealed record ReviewListResponse(IReadOnlyList<ReviewLine> Items, int RadiusMetres);

/// <param name="Reference">Null until it is added after fieldwork.</param>
/// <param name="PortalUrl">The address of the portal itself.</param>
public sealed record AuditPortal(string PortalName, string PortalUrl, string? Reference, string? Link);

/// <param name="Comments">What needs to change after a return, or what was added on approval.</param>
public sealed record ReviewView(
    string Status,
    DateTimeOffset SentAt,
    string SentBy,
    string ReviewerName,
    string? Note,
    string? DraftFileName,
    int TimesReturned,
    string? Comments,
    DateTimeOffset? DecidedAt);

public sealed record ReviewerOption(Guid Id, string Name);

/// <param name="Decide">The reader may approve or return it now.</param>
/// <param name="OwnAudit">It waits for a decision the reader could make, had they not carried out the audit themselves.</param>
public sealed record ReviewRights(bool EditReference, bool Send, bool Decide, bool OwnAudit);

/// <summary>The portal reference of one audit and its internal review.</summary>
/// <param name="Needed">The scheme asks for an internal review before portal submission.</param>
/// <param name="DistanceMetres">From the facility pin to the check-in, when it was too far. Otherwise null.</param>
/// <param name="ManualReason">Why Operations confirmed the visit. Null when the auditor checked in.</param>
/// <param name="Reviewers">Who it can be sent to. Empty when the reader cannot send it now.</param>
public sealed record AuditReviewDetail(
    Guid AuditId,
    bool Needed,
    AuditPortal Portal,
    ReviewView? Review,
    IReadOnlyList<string> Checks,
    int? DistanceMetres,
    string? ManualReason,
    IReadOnlyList<ReviewerOption> Reviewers,
    ReviewRights Can);

public sealed record PortalReferenceRequest(string? Reference, string? Link);

public sealed record SendReviewRequest(Guid? ReviewerId, string? Note);

/// <param name="Checks">The numbers of the quality checks the reviewer ticked, from 0. All are needed.</param>
public sealed record ApproveReviewRequest(IReadOnlyList<int>? Checks, string? Comments);
