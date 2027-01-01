namespace Crm.Clients.Domain.Billing;

/// <summary>How far a tax invoice has been paid. Worked out from the receipts and credit notes, not stored.</summary>
public enum InvoiceStatus
{
    Unpaid = 0,
    PartPaid = 1,

    /// <summary>A balance is still due and the due date has passed.</summary>
    Overdue = 2,
    Paid = 3,
}

/// <summary>Whether the invoice has been registered on the government e-invoice portal.</summary>
public enum IrnStatus
{
    /// <summary>An export invoice in US dollars is not registered.</summary>
    NotApplicable = 0,
    Pending = 1,
    Registered = 2,
}

public enum CreditNoteReason
{
    AuditCancelled = 0,
    AuditRescheduled = 1,
    LodgingOrTravelNotUsed = 2,
    BillingError = 3,
}

/// <summary>The figures and tax wording of an invoice, copied from the accepted quotation and the business details when it is raised.</summary>
/// <param name="TaxTreatment">Export, IntraState or InterState.</param>
public sealed record InvoiceFigures(
    decimal Subtotal, decimal DiscountPercent, decimal Net, string TaxTreatment, decimal TaxRatePercent, decimal Tax, decimal Total,
    string SacCode, string? LutNumber);

/// <summary>
/// The original GST tax invoice for a proforma (SRS FR-FIN-04). Its number is final: an invoice
/// is never changed or deleted, only reduced by credit notes (FR-FIN-06).
/// </summary>
public sealed class TaxInvoice
{
    /// <summary>GST allows an invoice number of at most 16 characters.</summary>
    public const int NumberMaxLength = 16;
    public const int DueInDays = 15;

    private readonly List<CreditNote> _creditNotes = [];

    private TaxInvoice()
    {
    }

    internal TaxInvoice(Guid proformaId, string number, InvoiceFigures figures, string currency, Guid by, DateOnly today, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        ProformaId = proformaId;
        Number = number;
        Subtotal = figures.Subtotal;
        DiscountPercent = figures.DiscountPercent;
        NetAmount = figures.Net;
        TaxTreatment = figures.TaxTreatment;
        TaxRatePercent = figures.TaxRatePercent;
        TaxAmount = figures.Tax;
        TotalAmount = figures.Total;
        SacCode = figures.SacCode;
        LutNumber = figures.LutNumber;
        Irn = currency == Commercial.Currencies.Dollar ? IrnStatus.NotApplicable : IrnStatus.Pending;
        IssuedOn = today;
        DueOn = today.AddDays(DueInDays);
        CreatedBy = by;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>For people and for GST: INV-2026-27-009.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid ProformaId { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal DiscountPercent { get; private set; }

    /// <summary>The taxable value.</summary>
    public decimal NetAmount { get; private set; }

    public string TaxTreatment { get; private set; } = string.Empty;

    public decimal TaxRatePercent { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal TotalAmount { get; private set; }

    public string SacCode { get; private set; } = string.Empty;

    /// <summary>The letter of undertaking an export invoice is raised under.</summary>
    public string? LutNumber { get; private set; }

    public IrnStatus Irn { get; private set; }

    public DateTimeOffset? IrnRegisteredAt { get; private set; }

    public Guid? IrnRegisteredBy { get; private set; }

    public DateOnly IssuedOn { get; private set; }

    public DateOnly DueOn { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<CreditNote> CreditNotes => _creditNotes;

    public decimal Credited => _creditNotes.Sum(c => c.Amount);

    /// <summary>The most a further credit note can be: the invoice cannot be credited beyond its total.</summary>
    public decimal CreditLimit => Math.Max(0m, TotalAmount - Credited);

    public static string NumberFor(string financialYear, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"INV-{financialYear}-{sequence:D3}");

    public InvoiceStatus StatusOn(DateOnly today, decimal received)
    {
        var balance = BalanceAfter(received);
        return balance <= 0 ? InvoiceStatus.Paid
            : DueOn < today ? InvoiceStatus.Overdue
            : balance < TotalAmount ? InvoiceStatus.PartPaid
            : InvoiceStatus.Unpaid;
    }

    /// <summary>What the client still owes once the receipts and credit notes are taken off.</summary>
    public decimal BalanceAfter(decimal received) => Math.Max(0m, TotalAmount - received - Credited);

    /// <summary>What the client is owed back, when credit notes and receipts together exceed the invoice.</summary>
    public decimal RefundDueAfter(decimal received) => Math.Max(0m, received + Credited - TotalAmount);

    /// <summary>Records that the invoice has been registered on the e-invoice portal.</summary>
    public bool MarkRegistered(Guid by, DateTimeOffset now)
    {
        if (Irn != IrnStatus.Pending)
        {
            return false;
        }

        Irn = IrnStatus.Registered;
        IrnRegisteredBy = by;
        IrnRegisteredAt = now;
        return true;
    }

    internal CreditNote? AddCreditNote(string number, decimal amount, DateOnly issuedOn, CreditNoteReason reason, string? notes, Guid by, DateTimeOffset now)
    {
        if (amount <= 0 || amount > CreditLimit || issuedOn < IssuedOn)
        {
            return null;
        }

        var note = new CreditNote(Id, number, amount, issuedOn, reason, notes, by, now);
        _creditNotes.Add(note);
        return note;
    }
}

/// <summary>A reduction of a tax invoice, with tax, for a cancellation, a change or an error.</summary>
public sealed class CreditNote
{
    public const int NotesMaxLength = 500;

    private CreditNote()
    {
    }

    internal CreditNote(Guid invoiceId, string number, decimal amount, DateOnly issuedOn, CreditNoteReason reason, string? notes, Guid by, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        InvoiceId = invoiceId;
        Number = number;
        Amount = amount;
        IssuedOn = issuedOn;
        Reason = reason;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        CreatedBy = by;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>For people and for GST: CN-2026-27-002.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid InvoiceId { get; private set; }

    /// <summary>The amount taken off the invoice, with tax.</summary>
    public decimal Amount { get; private set; }

    public DateOnly IssuedOn { get; private set; }

    public CreditNoteReason Reason { get; private set; }

    public string? Notes { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static string NumberFor(string financialYear, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"CN-{financialYear}-{sequence:D3}");
}
