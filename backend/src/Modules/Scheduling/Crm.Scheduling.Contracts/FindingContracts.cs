namespace Crm.Scheduling.Contracts;

/// <summary>One finding, as it is followed here. The full text and the facility's answer are on the portal.</summary>
/// <param name="Link">The audit's record on the portal.</param>
/// <param name="Status">Open, Submitted or Closed.</param>
/// <param name="Overdue">Not closed, and past its due date.</param>
/// <param name="CanChange">The reader may edit it and move it on. Nothing changes once the audit is closed.</param>
public sealed record FindingLine(
    Guid Id,
    string Number,
    Guid AuditId,
    string AuditNumber,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string Reference,
    string Link,
    string Title,
    string Severity,
    DateOnly RaisedOn,
    DateOnly DueOn,
    string Status,
    bool Overdue,
    DateOnly? ClosedOn,
    bool CanChange);

/// <summary>An audit that a finding can be added to.</summary>
public sealed record FindingAuditOption(Guid AuditId, string Number, string CompanyName, string FacilityName);

/// <param name="Audits">Audits to add a finding to. Empty for a reader who may not.</param>
/// <param name="CanUpdate">The reader follows the findings of every audit: Operations.</param>
public sealed record FindingListResponse(IReadOnlyList<FindingLine> Items, IReadOnlyList<FindingAuditOption> Audits, bool CanUpdate, DateOnly Today);

/// <param name="Days">How long a facility has to correct it.</param>
public sealed record SeverityOption(string Name, int Days);

/// <param name="Close">The reader may close the audit, once no finding is open.</param>
public sealed record FindingRights(bool Add, bool Close);

/// <summary>The findings of one audit, and what is needed to add another.</summary>
/// <param name="Released">Findings are added once the report is released.</param>
/// <param name="NextReference">A reference to start from: that of the audit with the next number.</param>
/// <param name="PublishedOn">When the report came out. Due dates are counted from it.</param>
public sealed record AuditFindings(
    Guid AuditId,
    string AuditNumber,
    string SchemeName,
    string PortalName,
    bool Released,
    string NextReference,
    DateOnly? PublishedOn,
    IReadOnlyList<SeverityOption> Severities,
    IReadOnlyList<FindingLine> Items,
    FindingRights Can,
    DateOnly Today);

public sealed record FindingRequest(string? Reference, string? Title, string? Severity, DateOnly? DueOn);

/// <param name="Status">Open, Submitted or Closed.</param>
public sealed record FindingStatusRequest(string? Status);

public sealed record FindingIdsRequest(IReadOnlyList<Guid>? Ids);

/// <param name="Done">How many were changed or reminded. Those already closed are left out.</param>
public sealed record FindingsDoneResponse(int Done);

/// <summary>A finding as the client sees it on their link to the report.</summary>
public sealed record ClientFinding(string Title, string Severity, DateOnly DueOn, string Status, bool Overdue);
