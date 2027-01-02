namespace Crm.Portals.Contracts;

/// <summary>One scheme as the office sets it up.</summary>
/// <param name="Code">The short key other records keep. It never changes.</param>
/// <param name="Status">Draft or Live. Only a live scheme is offered on new leads and enrollments.</param>
/// <param name="Audits">How many audits there are of this scheme.</param>
public sealed record SchemeDetail(
    Guid Id,
    string Code,
    string Name,
    string PortalName,
    string PortalUrl,
    string FacilityIdLabel,
    string Qualification,
    string Status,
    bool ReviewRequired,
    bool StoresReport,
    int LateAfterDays,
    IReadOnlyList<SchemeSeveritySummary> Severities,
    IReadOnlyList<string> Stages,
    int Audits);

public sealed record SchemeListResponse(IReadOnlyList<SchemeDetail> Items, bool CanManage);

/// <param name="Severities">The most serious first.</param>
/// <param name="Stages">In the order an audit passes through them. The last is the published report.</param>
public sealed record SchemeRequest(
    string? Name,
    string? PortalName,
    string? PortalUrl,
    string? FacilityIdLabel,
    string? Qualification,
    string? Status,
    bool ReviewRequired,
    bool StoresReport,
    int? LateAfterDays,
    IReadOnlyList<SchemeSeverityRequest>? Severities,
    IReadOnlyList<string?>? Stages);

public sealed record SchemeSeverityRequest(string? Name, int? Days);
