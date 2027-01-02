namespace Crm.Scheduling.Contracts;

/// <summary>One audit on the list of all audits.</summary>
/// <param name="Status">ReadyToSchedule, Scheduled, InProgress, FieldworkDone, UnderReview, Returned, SubmittedOnPortal, ReportReleased, FindingsOpen, Closed or Cancelled.</param>
/// <param name="OpenedOn">The day the advance was in and the audit could be planned.</param>
/// <param name="TimesRescheduled">Counted on the list of all audits only.</param>
/// <param name="PortalReference">Null when there is none, or the reader may not see it yet.</param>
/// <param name="Date">The dates as the reader may see them.</param>
public sealed record AuditListItem(
    Guid AuditId,
    string Number,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string? Communication,
    AuditDateView Date,
    Guid? AuditorId,
    string? AuditorName,
    int ManDays,
    string Status,
    DateOnly OpenedOn,
    int TimesRescheduled = 0,
    string? PortalReference = null);

/// <param name="CanUpdate">The reader may allocate, reschedule, reassign and cancel.</param>
public sealed record AuditListResponse(IReadOnlyList<AuditListItem> Items, bool CanUpdate);

/// <summary>A record in another module that this audit came from.</summary>
/// <param name="Status">Only for a proforma: Unpaid, PartPaid, Overdue or Paid.</param>
public sealed record LinkedRecord(Guid Id, string Number, string? Status = null);

/// <summary>The commercial records behind the audit. Each is null when the reader may not open it, or there is none.</summary>
public sealed record AuditLinks(LinkedRecord? Enrollment, LinkedRecord? Quotation, LinkedRecord? Proforma, LinkedRecord? Invoice);

/// <param name="Phone">Masked. It is shown in full through the company's contact, with a reason.</param>
public sealed record AuditSiteContact(Guid ContactId, string Name, string Phone);

/// <param name="Linked">The reader may open the facility and the company.</param>
public sealed record AuditFacility(
    Guid FacilityId,
    string Name,
    Guid CompanyId,
    string CompanyLegalName,
    string? Address,
    int Workers,
    IReadOnlyList<string> Processes,
    AuditSiteContact? Contact,
    bool Linked);

/// <param name="Decision">Go, GoWithConditions or NoGo. Null while it is open.</param>
public sealed record AuditResearch(string Risk, string? Decision, string? Conditions);

/// <param name="Kind">ReadyToSchedule, Scheduled, Rescheduled, Reassigned, InProgress, FieldworkDone, UnderReview, Returned, ReviewApproved, SubmittedOnPortal, ReportReleased, FindingsOpen, Closed or Cancelled.</param>
/// <param name="Detail">
/// Left out when a reason may name a date the reader may not know, of the internal review for a reader without access
/// to it, and of the portal submission for a reader who sees the portal record only after release.
/// </param>
/// <param name="Charge">What Finance is to bill. Null when there is none, or the reader does not work with billing.</param>
public sealed record AuditHistoryLine(string Kind, string? Detail, string? RequestedBy, decimal? Charge, DateTimeOffset At);

public sealed record AuditRights(bool Allocate, bool Reschedule, bool Reassign, bool Cancel, bool SetSecretDates);

/// <summary>One audit from payment to closure.</summary>
/// <param name="Edit">The dates for the reschedule form. Null when none are set, or the reader may not see them.</param>
/// <param name="Offers">Null when the reader may not see offers.</param>
/// <param name="ReviewNeeded">The scheme asks for an internal review before portal submission.</param>
/// <param name="Research">Null when the reader may not see research, or there is none.</param>
public sealed record AuditDetail(
    Guid AuditId,
    string Number,
    string Status,
    string CompanyName,
    string SchemeName,
    string? Communication,
    AuditDateView Date,
    int ManDays,
    Guid? AuditorId,
    string? AuditorName,
    string? AuditorEmployment,
    bool ClientConfirmed,
    int TimesRescheduled,
    bool ReviewNeeded,
    AuditFacility Facility,
    AuditLinks Links,
    AuditResearch? Research,
    IReadOnlyList<OfferLine>? Offers,
    IReadOnlyList<AuditHistoryLine> History,
    AuditDatesResponse? Edit,
    IReadOnlyList<ClosedDays> ClosedDays,
    DateOnly Today,
    AuditRights Can);

/// <param name="RequestedBy">Client, Auditor or Consultancy.</param>
/// <param name="Charge">Charged under the agreement, for Finance to bill.</param>
public sealed record RescheduleRequest(SetDatesRequest? Dates, string? RequestedBy, decimal? Charge, string? Reason);

/// <param name="AuditorKept">False when the auditor cannot take the new dates, so the audit went back to allocation.</param>
public sealed record RescheduleResponse(bool AuditorKept, AuditDetail Audit);

/// <param name="RequestedBy">Client, Consultancy or Scheme.</param>
public sealed record CancelAuditRequest(string? RequestedBy, decimal? Charge, string? Reason);

public sealed record CalendarPeriod(DateOnly From, DateOnly To);

/// <param name="Busy">
/// Days an auditor may be away on an audit whose date is sealed for the reader. This is the whole date
/// range the client was told, never the exact day. An unannounced audit is not shown here at all.
/// </param>
public sealed record CalendarAuditor(Guid AuditorId, string Name, string Employment, IReadOnlyList<CalendarPeriod> Leave, IReadOnlyList<CalendarPeriod> Busy);

/// <param name="Audits">Every audit that has dates and is not cancelled, the sealed ones included.</param>
public sealed record CalendarResponse(DateOnly Today, IReadOnlyList<AuditListItem> Audits, IReadOnlyList<CalendarAuditor> Auditors);
