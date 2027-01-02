namespace Crm.Scheduling.Contracts;

public sealed record ReasonRequest(string? Reason);

/// <summary>
/// The dates of an audit as one reader may see them. When the exact day is sealed for the
/// reader, <see cref="FirstDay"/> and <see cref="LastDay"/> are null and <see cref="Sealed"/> is true.
/// </summary>
/// <param name="Set">Whether a first day has been chosen.</param>
/// <param name="WindowFrom">The date range. Null for an announced audit, and for an unannounced one the reader may not see.</param>
public sealed record AuditDateView(bool Set, bool Sealed, DateOnly? FirstDay, DateOnly? LastDay, DateOnly? WindowFrom, DateOnly? WindowTo);

/// <param name="Stage">SetDates, ChooseAuditor or Offered.</param>
public sealed record AllocationListItem(Guid AuditId, string Number, string FacilityName, string CompanyName, string SchemeName, string Stage);

public sealed record AllocationRights(bool SetDates, bool SetSecretDates, bool Allocate, bool UpdateOffers);

public sealed record AllocationListResponse(IReadOnlyList<AllocationListItem> Items, AllocationRights Can);

/// <param name="Detail">What was found. Replaced by "Passed" or "Not passed" when the reader may not see the audit date.</param>
public sealed record RuleLine(bool Passed, string Rule, string Detail);

/// <param name="DistanceKm">From the auditor's base city to the facility. Null when the facility has no map position.</param>
/// <param name="LocalLanguage">The language spoken where the facility is. Null when none is known, and English is checked.</param>
/// <param name="Cost">The fee of an external auditor, or the man-day cost of an employee, for this audit.</param>
/// <param name="Fee">The fee first proposed on an offer. Zero for an employee.</param>
/// <param name="EarlierReply">Declined or Expired, when this auditor was already offered this audit.</param>
/// <param name="Employment">Full time, Freelancer or Contract.</param>
public sealed record CandidateLine(
    Guid AuditorId,
    string Name,
    string Type,
    string Employment,
    string? FirmName,
    string BaseCity,
    bool Eligible,
    int? DistanceKm,
    string? LocalLanguage,
    bool SpeaksLocal,
    decimal Cost,
    decimal Fee,
    string? EarlierReply,
    IReadOnlyList<RuleLine> Rules);

/// <param name="AuditOpen">The audit still needs an auditor, so another can be chosen.</param>
/// <param name="Audit">The dates as the reader may see them.</param>
public sealed record OfferLine(
    Guid Id,
    string Number,
    Guid AuditId,
    string AuditNumber,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    Guid AuditorId,
    string AuditorName,
    string AuditorType,
    string Employment,
    DateOnly SentOn,
    DateTimeOffset ExpiresAt,
    decimal Fee,
    string Currency,
    IReadOnlyList<string> SentBy,
    string Status,
    string? Reason,
    bool AuditOpen);

public sealed record ClosedDays(DateOnly From, DateOnly To, string? Reason);

/// <summary>The dates as they are, for the form that changes them. Sent only to a reader who may see the exact day.</summary>
public sealed record AuditDatesResponse(string Communication, DateOnly? WindowFrom, DateOnly? WindowTo, DateOnly FirstDay, bool ClientConfirmed);

/// <summary>One audit that needs an auditor, with everyone who could take it.</summary>
/// <param name="Communication">Announced, SemiAnnounced or Unannounced. Null until the dates are set.</param>
/// <param name="Edit">Null when no date is set, or the reader may not see it.</param>
/// <param name="Candidates">Empty until the dates are set. Eligible auditors first, best match first.</param>
public sealed record AllocationDetail(
    Guid AuditId,
    string Number,
    string Status,
    Guid CompanyId,
    string CompanyName,
    string CompanyLegalName,
    string FacilityName,
    string? City,
    string SchemeName,
    int ManDays,
    string? Communication,
    AuditDateView Date,
    bool ClientConfirmed,
    AuditDatesResponse? Edit,
    IReadOnlyList<ClosedDays> ClosedDays,
    OfferLine? OpenOffer,
    IReadOnlyList<CandidateLine> Candidates,
    IReadOnlyList<OfferLine> Offers,
    DateOnly Today,
    int OfferExpiryHours,
    AllocationRights Can);

public sealed record SetDatesRequest(string? Communication, DateOnly? WindowFrom, DateOnly? WindowTo, DateOnly? FirstDay, bool ClientConfirmed);

/// <param name="Channels">How the offer goes out: In-app, Email, WhatsApp. At least one.</param>
public sealed record SendOfferRequest(Guid AuditorId, decimal? Fee, int ExpiresInHours, IReadOnlyList<string>? Channels, string? Note);

/// <summary>An offer as the auditor it was sent to sees it.</summary>
/// <param name="FirstDay">The exact day, for an announced audit only. The others show the date range until the offer is accepted.</param>
/// <param name="Fee">Null for a full-time auditor, who is not paid by the audit.</param>
/// <param name="DistanceKm">From the auditor's base city. Null when the facility has no map position.</param>
public sealed record MyOfferLine(
    Guid Id,
    string Number,
    string FacilityName,
    string CompanyName,
    string? City,
    string SchemeName,
    int ManDays,
    string Communication,
    DateOnly? FirstDay,
    DateOnly? LastDay,
    DateOnly? WindowFrom,
    DateOnly? WindowTo,
    decimal? Fee,
    string Currency,
    int? DistanceKm,
    DateOnly SentOn,
    DateTimeOffset ExpiresAt,
    string? Note,
    string Status,
    string? Reason);

/// <summary>An audit the auditor has accepted. They see the exact day, even when it is kept from the client.</summary>
public sealed record MyAuditLine(
    Guid AuditId,
    string Number,
    string FacilityName,
    string CompanyName,
    string SchemeName,
    string? Address,
    double? Latitude,
    double? Longitude,
    string Communication,
    DateOnly FirstDay,
    DateOnly LastDay,
    int ManDays,
    string Status);

/// <summary>Everything a signed-in auditor has been offered and has booked.</summary>
/// <param name="Booked">Audits still to visit, and the one the auditor is at.</param>
/// <param name="ToComplete">Audits after fieldwork that are not closed, latest first.</param>
/// <param name="Closed">Audits that are closed, latest first.</param>
/// <param name="CheckInRadiusMetres">A check-in further than this from the facility pin is flagged.</param>
public sealed record MyWorkResponse(
    IReadOnlyList<MyOfferLine> Offers,
    IReadOnlyList<MyAuditLine> Booked,
    IReadOnlyList<MyAuditLine> ToComplete,
    IReadOnlyList<MyAuditLine> Closed,
    bool External,
    bool ConductAccepted,
    string BaseCity,
    IReadOnlyList<string> DeclineReasons,
    DateOnly Today,
    int CheckInRadiusMetres);

/// <param name="Conflict">Whether the auditor has a tie to the facility, its company or the paying party. Must be answered.</param>
/// <param name="Agreed">The auditor accepts the dates, man-days and fee. Needed when there is no conflict.</param>
public sealed record MyAcceptRequest(bool? Conflict, string? ConflictDetails, bool Agreed);

public sealed record MyDeclineRequest(string? Reason, string? Details);

/// <param name="Status">Accepted or Declined.</param>
/// <param name="FirstDay">The first day on site, once accepted.</param>
public sealed record MyReplyResponse(string Status, DateOnly? FirstDay);

public sealed record OfferListResponse(IReadOnlyList<OfferLine> Items, bool CanCreate, bool CanUpdate);

public sealed record AllocationSettingsResponse(int RotationMonths, int OfferExpiryHours, int CheckInRadiusMetres, bool CanEdit);

/// <param name="CheckInRadiusMetres">A check-in further than this from the facility pin is flagged. 500 when left out.</param>
public sealed record AllocationSettingsRequest(int RotationMonths, int OfferExpiryHours, int? CheckInRadiusMetres = null);
