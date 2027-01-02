namespace Crm.Scheduling.Contracts;

/// <param name="Expenses">The approved claims so far. Fixed once the payable is approved.</param>
/// <param name="Net">What is paid: fee and expenses, less the tax deducted.</param>
/// <param name="WaitingClaims">Claims that Operations has still to decide. While there are any, the payable cannot be approved.</param>
/// <param name="Status">Raised, Approved or Paid.</param>
public sealed record PayableLine(
    Guid Id,
    string Number,
    Guid AuditId,
    string AuditNumber,
    string FacilityName,
    string CompanyName,
    string Scheme,
    Guid AuditorId,
    string AuditorName,
    bool External,
    DateOnly RaisedOn,
    decimal Fee,
    decimal Expenses,
    decimal TaxDeducted,
    decimal Net,
    string Currency,
    int WaitingClaims,
    string Status,
    DateOnly? PaidOn,
    string? Reference);

/// <param name="Margin">The reader may see the margin per audit.</param>
public sealed record PayableRights(bool Approve, bool Pay, bool Margin);

public sealed record PayableListResponse(IReadOnlyList<PayableLine> Items, PayableRights Can);

/// <param name="Rate">What the auditor charges today. Null for an employee.</param>
/// <param name="PerAudit">The rate is for the whole audit, not for a day.</param>
/// <param name="Mode">Neft, Rtgs, Upi or Cheque. Null until it is paid, and when nothing was owed.</param>
/// <param name="SuggestedTax">Only a suggestion for the form.</param>
public sealed record PayableDetail(
    PayableLine Payable,
    int ManDays,
    decimal? Rate,
    bool PerAudit,
    string? Mode,
    IReadOnlyList<ExpenseLine> Claims,
    decimal SuggestedTax,
    DateOnly Today,
    PayableRights Can);

public sealed record PayableIdsRequest(IReadOnlyList<Guid>? Ids);

/// <param name="Waiting">Payables left alone because a claim on their audit is not decided yet.</param>
public sealed record PayablesApprovedResponse(int Approved, int Waiting);

public sealed record RecordPayoutRequest(decimal? TaxDeducted, DateOnly? PaidOn, string? Mode, string? Reference);

/// <summary>What one audit earned and cost (SRS FR-PAY-05).</summary>
/// <param name="Currency">The currency of the revenue. Costs are always in rupees.</param>
/// <param name="Margin">Null when the revenue is not in rupees, because no exchange rate is kept.</param>
public sealed record MarginLine(
    Guid AuditId,
    string AuditNumber,
    string CompanyName,
    string Scheme,
    string AuditorName,
    bool External,
    string Currency,
    decimal Revenue,
    decimal Fee,
    decimal Expenses,
    decimal? Margin,
    decimal? MarginPercent);

public sealed record MarginResponse(IReadOnlyList<MarginLine> Items);
