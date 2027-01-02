namespace Crm.Scheduling.Contracts;

/// <summary>One audit on the visits list: arrived, or booked and still to arrive.</summary>
/// <param name="Date">The planned dates as the reader may see them. Open to everyone once the auditor has arrived.</param>
/// <param name="DistanceMetres">From the facility pin to the check-in. Null for a manual visit or a facility without a pin.</param>
/// <param name="State">Pending, Manual, Outside, Within or NoPin.</param>
public sealed record VisitLine(
    Guid AuditId,
    string Number,
    string CompanyName,
    string FacilityName,
    Guid? AuditorId,
    string AuditorName,
    AuditDateView Date,
    DateTimeOffset? CheckInAt,
    DateTimeOffset? CheckOutAt,
    int? DaysOnSite,
    int? DistanceMetres,
    string State);

/// <param name="CanConfirm">The reader may confirm a visit for an auditor who could not check in.</param>
public sealed record VisitListResponse(IReadOnlyList<VisitLine> Items, int RadiusMetres, bool CanConfirm);

/// <param name="RecordedBy">The auditor who checked in, or the person who confirmed the visit.</param>
/// <param name="CheckOutReason">Why the office confirmed the end of fieldwork. Null when the auditor checked out.</param>
public sealed record VisitView(
    DateTimeOffset CheckInAt,
    DateTimeOffset? CheckOutAt,
    string RecordedBy,
    bool Manual,
    string? ManualReason,
    int? DistanceMetres,
    bool Outside,
    string? CheckOutBy,
    string? CheckOutReason);

/// <param name="Status">Submitted, Approved or Rejected.</param>
/// <param name="Reason">Why it was rejected.</param>
public sealed record ExpenseLine(
    Guid Id,
    string Number,
    Guid AuditId,
    string AuditNumber,
    string CompanyName,
    string FacilityName,
    Guid AuditorId,
    string AuditorName,
    string Type,
    string? From,
    string? To,
    decimal? Kilometres,
    DateOnly SpentOn,
    decimal Amount,
    string Currency,
    string Description,
    string ReceiptFileName,
    string Status,
    string? Reason);

/// <param name="Confirm">Confirm the arrival for the auditor.</param>
/// <param name="ConfirmFieldwork">Confirm the end of fieldwork for the auditor.</param>
/// <param name="Mine">The reader is the auditor on this audit.</param>
public sealed record AuditVisitRights(bool Confirm, bool ConfirmFieldwork, bool Approve, bool Mine, bool CheckIn, bool CheckOut, bool AddExpense);

/// <summary>One audit with its visit and what was claimed for it.</summary>
/// <param name="Expenses">Null when the reader may not see expenses.</param>
public sealed record AuditVisitDetail(
    Guid AuditId,
    string Number,
    string Status,
    string FacilityName,
    string CompanyName,
    string SchemeName,
    string? Address,
    double? Latitude,
    double? Longitude,
    int ManDays,
    string? Communication,
    AuditDateView Date,
    string? AuditorName,
    VisitView? Visit,
    IReadOnlyList<ExpenseLine>? Expenses,
    int RadiusMetres,
    DateOnly Today,
    AuditVisitRights Can);

/// <param name="Time">The arrival time on a 24-hour clock, for example 09:30.</param>
public sealed record ManualVisitRequest(DateOnly? Date, string? Time, string? Reason);

/// <summary>Where the phone is, as its browser reports it.</summary>
public sealed record PositionRequest(double? Latitude, double? Longitude);

/// <summary>An audit on the auditor's check-in page.</summary>
/// <param name="State">Manual, Outside, Within or NoPin, once checked in. Otherwise Pending.</param>
public sealed record MyVisitLine(
    Guid AuditId,
    string Number,
    string FacilityName,
    string CompanyName,
    double? Latitude,
    double? Longitude,
    DateOnly FirstDay,
    DateTimeOffset? CheckInAt,
    DateTimeOffset? CheckOutAt,
    string State);

/// <param name="OnSite">Checked in and not yet out.</param>
/// <param name="Due">Booked audits whose first day is today or earlier.</param>
/// <param name="Next">The next booked audit after today.</param>
public sealed record MyVisitsResponse(
    IReadOnlyList<MyVisitLine> OnSite,
    IReadOnlyList<MyVisitLine> Due,
    MyVisitLine? Next,
    IReadOnlyList<MyVisitLine> Earlier,
    int RadiusMetres,
    DateOnly Today);

public sealed record ExpenseListResponse(IReadOnlyList<ExpenseLine> Items, bool CanApprove);

public sealed record ExpenseAuditOption(Guid AuditId, string FacilityName, string Number, DateOnly FirstDay);

/// <param name="Audits">The auditor's audits that can take a claim: those they have arrived at.</param>
public sealed record MyExpensesResponse(IReadOnlyList<ExpenseLine> Items, IReadOnlyList<ExpenseAuditOption> Audits, DateOnly Today);

/// <param name="From">Travel only.</param>
/// <param name="Kilometres">Travel only, and optional.</param>
public sealed record ExpenseRequest(
    Guid? AuditId, string? Type, string? From, string? To, decimal? Kilometres, DateOnly? SpentOn, decimal? Amount, string? Description);

public sealed record ApproveExpensesRequest(IReadOnlyList<Guid>? Ids);

public sealed record ApprovedExpensesResponse(int Approved);
