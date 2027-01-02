namespace Crm.Scheduling.Contracts;

/// <summary>One audit on the portal tracking list.</summary>
/// <param name="Reference">Null until it is added after fieldwork.</param>
/// <param name="Stages">The stages of the scheme, in order.</param>
/// <param name="Stage">The place of the stage reached, from 0. Null without a reference.</param>
/// <param name="Late">The stage has not been updated for longer than the scheme allows.</param>
public sealed record PortalLine(
    Guid AuditId,
    string Number,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string AuditorName,
    string Status,
    string PortalName,
    string PortalUrl,
    string? Reference,
    string? Link,
    IReadOnlyList<string> Stages,
    int? Stage,
    DateOnly? LastUpdateOn,
    bool Late,
    DateOnly? SubmittedOn,
    DateOnly? PublishedOn);

/// <param name="CanUpdate">The reader keeps the portal records: Operations.</param>
public sealed record PortalListResponse(IReadOnlyList<PortalLine> Items, bool CanUpdate, DateOnly Today);

/// <param name="ReachedOn">Null when it is not reached, or the day was not recorded.</param>
public sealed record PortalStageView(string Name, bool Reached, DateOnly? ReachedOn);

/// <param name="Release">The report may be released to the client now.</param>
/// <param name="NewLink">A new link to the stored report may be made for the client.</param>
public sealed record PortalRights(bool EditReference, bool UpdateStage, bool Submit, bool Release, bool NewLink);

/// <summary>The record of one audit on the portal, and what the reader may do next.</summary>
/// <param name="PortalUrl">The address of the portal itself.</param>
/// <param name="LateDays">Days without an update, when that is more than the scheme allows. Otherwise null.</param>
/// <param name="StoresReport">The terms of the scheme allow a copy of the report to be kept.</param>
/// <param name="ReleasedThrough">SecureLink or PortalNotice. Null until the report is released.</param>
/// <param name="FirstDay">The first day on site. A submission cannot be earlier.</param>
/// <param name="LinkToken">The secret of the client's link. Given once, in answer to the request that made it.</param>
public sealed record AuditPortalDetail(
    Guid AuditId,
    string SchemeName,
    string PortalName,
    string PortalUrl,
    string? Reference,
    string? Link,
    IReadOnlyList<PortalStageView> Stages,
    int? Stage,
    DateOnly? LastUpdateOn,
    int? LateDays,
    int LateAfterDays,
    DateOnly? SubmittedOn,
    DateOnly? PublishedOn,
    bool StoresReport,
    string? ReportFileName,
    string? ReleasedThrough,
    DateTimeOffset? LinkExpiresAt,
    DateOnly? FirstDay,
    DateOnly Today,
    PortalRights Can,
    string? LinkToken = null);

public sealed record PortalReferenceRequest(string? Reference, string? Link);

/// <param name="Stage">The place of the new stage in the stages of the scheme, from 0.</param>
public sealed record PortalStageRequest(int? Stage, DateOnly? ReachedOn);

public sealed record PortalSubmissionRequest(DateOnly? SubmittedOn, string? Note);

/// <param name="Method">SecureLink or PortalNotice.</param>
public sealed record ReleaseReportRequest(string? Method, DateOnly? PublishedOn);

/// <summary>What a client sees on their link to the report.</summary>
/// <param name="Findings">What the facility has to correct on the portal, first due first.</param>
public sealed record ClientReportResponse(
    string SchemeName, string FacilityName, string PortalName, string Reference, DateOnly PublishedOn, string FileName, DateTimeOffset ExpiresAt,
    IReadOnlyList<ClientFinding> Findings);
