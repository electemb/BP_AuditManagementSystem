namespace Crm.Clients.Contracts;

// ---------- Bank accounts ----------

/// <param name="Currency">INR or USD.</param>
public sealed record BankAccountRequest(string BankName, string AccountName, string AccountNumber, string? Ifsc, string? Swift, string Currency);

public sealed record BankAccountResponse(
    Guid Id, string BankName, string AccountName, string AccountNumber, string? Ifsc, string? Swift, string Currency);

// ---------- Proforma invoices ----------

/// <param name="Amount">The advance asked for.</param>
/// <param name="Status">Unpaid, PartPaid, Overdue or Paid.</param>
/// <param name="ReadyToInvoice">True when the advance is in or a credit exception is approved, and no tax invoice exists yet.</param>
public sealed record ProformaListItem(
    Guid Id,
    string Number,
    Guid CompanyId,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    DateOnly IssuedOn,
    DateOnly DueOn,
    int AdvancePercent,
    string Currency,
    decimal Amount,
    decimal Received,
    string Status,
    bool HasCreditException,
    Guid? InvoiceId = null,
    string? InvoiceNumber = null,
    bool ReadyToInvoice = false);

public sealed record ProformaListResponse(
    IReadOnlyList<ProformaListItem> Items, IReadOnlyList<CreditExceptionResponse> CreditExceptions, bool CanRecord, bool CanApproveCredit);

/// <param name="Mode">Neft, Rtgs, Upi, Cheque or Wire.</param>
/// <param name="BankAccount">The organisation's account the money arrived in.</param>
public sealed record PaymentResponse(
    Guid Id,
    string Number,
    Guid ProformaId,
    string ProformaNumber,
    Guid CompanyId,
    string CompanyName,
    string CompanyLegalName,
    string FacilityName,
    DateOnly ReceivedOn,
    string Mode,
    string Reference,
    string BankAccount,
    string Currency,
    decimal Amount,
    string? AdviceFileName,
    string? RecordedBy);

public sealed record PaymentListResponse(IReadOnlyList<PaymentResponse> Items, OrganisationBlock Organisation, bool CanRecord);

/// <param name="Amount">The advance that was due when the exception was approved.</param>
/// <param name="Status">Approved, or Paid once the advance has been received.</param>
public sealed record CreditExceptionResponse(
    Guid Id,
    Guid ProformaId,
    string ProformaNumber,
    string CompanyName,
    string FacilityName,
    string Currency,
    decimal Amount,
    string Reason,
    DateOnly PayBy,
    string? FileName,
    string? ApprovedBy,
    DateOnly ApprovedOn,
    string Status);

public sealed record ProformaRights(bool EditAdvance, bool RecordPayment, bool ApproveCredit, bool CreateInvoice = false);

public sealed record ProformaLinks(Guid QuotationId, string QuotationNumber, Guid AgreementId, string AgreementNumber);

/// <param name="AdvanceDue">What is still missing from the advance.</param>
/// <param name="Outstanding">What is still missing from the whole fee.</param>
/// <param name="Clearance">AdvanceReceived or CreditException when the audit may be scheduled, otherwise empty.</param>
/// <param name="PayTo">The organisation's bank account in the proforma's currency, if one is set up.</param>
public sealed record ProformaResponse(
    ProformaListItem Summary,
    string CompanyLegalName,
    DocumentParties Document,
    IReadOnlyList<QuotationLineResponse> Lines,
    QuotationAmounts Amounts,
    decimal DiscountPercent,
    BankAccountResponse? PayTo,
    decimal AdvanceDue,
    decimal Outstanding,
    string? Clearance,
    IReadOnlyList<PaymentResponse> Payments,
    CreditExceptionResponse? CreditException,
    ProformaLinks Links,
    ProformaRights Can);

public sealed record AdvanceRequest(int AdvancePercent, DateOnly? DueOn);

/// <summary>A proforma money can still be received against.</summary>
/// <param name="Due">The advance still due, or the rest of the fee once the advance is in.</param>
/// <param name="Outstanding">The most a payment can be.</param>
/// <param name="AwaitingAdvance">True while the audit waits for the advance, so a credit exception can be approved.</param>
public sealed record PayableProforma(
    Guid Id, string Number, string CompanyName, string FacilityName, string Currency, decimal Due, decimal Outstanding, bool AwaitingAdvance);

public sealed record PaymentOptionsResponse(
    IReadOnlyList<PayableProforma> Proformas, IReadOnlyList<BankAccountResponse> BankAccounts, IReadOnlyList<string> Modes, DateOnly Today);

/// <summary>The proforma raised from an agreement, shown on the agreement.</summary>
public sealed record AgreementProformaLink(Guid Id, string Number, string Status);

// ---------- Tax invoices and credit notes ----------

/// <param name="TaxTreatment">Export, IntraState or InterState.</param>
/// <param name="Balance">What the client still owes after receipts and credit notes.</param>
/// <param name="Status">Unpaid, PartPaid, Overdue or Paid.</param>
public sealed record InvoiceListItem(
    Guid Id,
    string Number,
    Guid ProformaId,
    string ProformaNumber,
    Guid CompanyId,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    DateOnly IssuedOn,
    DateOnly DueOn,
    string TaxTreatment,
    string Currency,
    decimal TaxAmount,
    decimal Total,
    decimal Balance,
    string Status);

/// <param name="Reason">AuditCancelled, AuditRescheduled, LodgingOrTravelNotUsed or BillingError.</param>
/// <param name="Amount">The amount taken off the invoice, with tax.</param>
public sealed record CreditNoteResponse(
    Guid Id,
    string Number,
    Guid InvoiceId,
    string InvoiceNumber,
    string CompanyName,
    DateOnly IssuedOn,
    string Reason,
    string? Notes,
    string Currency,
    decimal Amount,
    string? CreatedBy);

/// <summary>A proforma a tax invoice can be raised for.</summary>
public sealed record InvoiceCandidate(Guid ProformaId, string Number, string CompanyName, string FacilityName, string Currency, decimal Total);

public sealed record InvoiceListResponse(
    IReadOnlyList<InvoiceListItem> Items,
    IReadOnlyList<CreditNoteResponse> CreditNotes,
    IReadOnlyList<InvoiceCandidate> Candidates,
    bool CanCreate,
    bool CanChange);

public sealed record InvoiceLinks(Guid ProformaId, string ProformaNumber, Guid QuotationId, string QuotationNumber);

public sealed record InvoiceRights(bool CreditNote, bool RecordPayment, bool RegisterIrn);

/// <param name="LutNumber">The letter of undertaking, on an export invoice.</param>
/// <param name="Received">Everything received against the proforma, all of it applied to this invoice.</param>
/// <param name="Credited">The sum of the credit notes.</param>
/// <param name="RefundDue">What the client is owed back when receipts and credit notes exceed the invoice.</param>
/// <param name="Irn">NotApplicable, Pending or Registered.</param>
/// <param name="CreditLimit">The most a further credit note can be.</param>
public sealed record InvoiceResponse(
    InvoiceListItem Summary,
    string CompanyLegalName,
    DocumentParties Document,
    IReadOnlyList<QuotationLineResponse> Lines,
    QuotationAmounts Amounts,
    decimal DiscountPercent,
    string? LutNumber,
    BankAccountResponse? PayTo,
    decimal Received,
    decimal Credited,
    decimal RefundDue,
    string Irn,
    decimal CreditLimit,
    IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<CreditNoteResponse> CreditNotes,
    InvoiceLinks Links,
    InvoiceRights Can);

public sealed record CreateInvoiceRequest(Guid ProformaId);

public sealed record CreditNoteRequest(decimal Amount, DateOnly? IssuedOn, string Reason, string? Notes);

/// <summary>What one client still owes in one currency, by days past the due date.</summary>
/// <param name="Buckets">Not yet due, 1 to 30 days, 31 to 60, 61 to 90, over 90.</param>
public sealed record OutstandingRow(Guid CompanyId, string CompanyName, string Currency, IReadOnlyList<decimal> Buckets, decimal Total);
