namespace Crm.Clients.Domain.Billing;

/// <summary>How far the advance on a proforma has been paid. Worked out from the receipts, not stored.</summary>
public enum ProformaStatus
{
    Unpaid = 0,
    PartPaid = 1,

    /// <summary>Nothing received and the due date has passed.</summary>
    Overdue = 2,
    Paid = 3,
}

public enum PaymentMode
{
    Neft = 0,
    Rtgs = 1,
    Upi = 2,
    Cheque = 3,
    Wire = 4,
}

/// <summary>Why an audit may be scheduled (SRS FR-FIN-03).</summary>
public enum SchedulingClearance
{
    AdvanceReceived = 0,
    CreditException = 1,
}

public sealed record StoredDocument(Guid FileId, string FileName);

/// <summary>What the client and the audit are called on the proforma, copied from the signed agreement.</summary>
public sealed record ProformaSubject(
    Guid AgreementId, Guid QuotationId, Guid CompanyId, string ClientLegalName, string FacilityName, string SchemeName);

public sealed record PaymentDetails(
    decimal Amount, DateOnly ReceivedOn, PaymentMode Mode, string Reference, string BankAccount, StoredDocument? Advice);

/// <summary>
/// The request for the advance, raised when an agreement is signed (SRS FR-FIN-01). Payments are
/// recorded against it, in part or in full, and the audit may be scheduled once the advance is
/// in or Finance has approved a credit exception (FR-FIN-02 and 03).
/// </summary>
public sealed class Proforma
{
    public const int NumberMaxLength = 24;
    public const int NameMaxLength = 200;
    public const int DueInDays = 7;
    public const int MinAdvancePercent = 1;

    private readonly List<Payment> _payments = [];

    private Proforma()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For people: PI-2026-27-009.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid AgreementId { get; private set; }

    public Guid QuotationId { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>The client's legal name, as printed on receipts.</summary>
    public string ClientLegalName { get; private set; } = string.Empty;

    public string FacilityName { get; private set; } = string.Empty;

    public string SchemeName { get; private set; } = string.Empty;

    public string Currency { get; private set; } = string.Empty;

    /// <summary>The whole fee with tax, as agreed.</summary>
    public decimal TotalAmount { get; private set; }

    public int AdvancePercent { get; private set; }

    /// <summary>The advance asked for: the share of the total, in whole rupees or dollars.</summary>
    public decimal Amount { get; private set; }

    public DateOnly IssuedOn { get; private set; }

    public DateOnly DueOn { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<Payment> Payments => _payments;

    public CreditException? Credit { get; private set; }

    /// <summary>The tax invoice raised for this proforma, once there is one.</summary>
    public TaxInvoice? Invoice { get; private set; }

    public decimal Received => _payments.Sum(p => p.Amount);

    /// <summary>What is still missing from the advance.</summary>
    public decimal AdvanceDue => Math.Max(0m, Amount - Received);

    /// <summary>What is still missing from the whole fee, less any credit notes. A payment cannot be larger than this.</summary>
    public decimal Outstanding => Math.Max(0m, TotalAmount - Received - (Invoice?.Credited ?? 0m));

    public bool AdvanceReceived => Received >= Amount;

    /// <summary>Null while the audit has to wait for the advance.</summary>
    public SchedulingClearance? Clearance =>
        AdvanceReceived ? SchedulingClearance.AdvanceReceived
        : Credit is not null ? SchedulingClearance.CreditException
        : null;

    public static string NumberFor(string financialYear, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"PI-{financialYear}-{sequence:D3}");

    public static decimal AdvanceOf(decimal total, int percent) => Math.Round(total * percent / 100m, 0, MidpointRounding.AwayFromZero);

    public static Proforma Create(
        string number, ProformaSubject subject, string currency, decimal total, int advancePercent, DateOnly today, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(),
            Number = number,
            AgreementId = subject.AgreementId,
            QuotationId = subject.QuotationId,
            CompanyId = subject.CompanyId,
            ClientLegalName = subject.ClientLegalName,
            FacilityName = subject.FacilityName,
            SchemeName = subject.SchemeName,
            Currency = currency,
            TotalAmount = total,
            AdvancePercent = advancePercent,
            Amount = AdvanceOf(total, advancePercent),
            IssuedOn = today,
            DueOn = today.AddDays(DueInDays),
            CreatedAt = now,
            UpdatedAt = now,
        };

    public ProformaStatus StatusOn(DateOnly today) =>
        AdvanceReceived ? ProformaStatus.Paid
        : Received > 0 ? ProformaStatus.PartPaid
        : DueOn < today ? ProformaStatus.Overdue
        : ProformaStatus.Unpaid;

    /// <summary>The advance can change only while nothing has been received and no credit exception rests on it.</summary>
    public bool ChangeAdvance(int percent, DateOnly dueOn, DateTimeOffset now)
    {
        if (_payments.Count > 0 || Credit is not null || percent is < MinAdvancePercent or > 100)
        {
            return false;
        }

        AdvancePercent = percent;
        Amount = AdvanceOf(TotalAmount, percent);
        DueOn = dueOn;
        UpdatedAt = now;
        return true;
    }

    /// <summary>Records money received. Part payments are allowed, up to the whole fee.</summary>
    /// <returns>Null when the amount is not positive or is more than is still due.</returns>
    public Payment? Receive(string number, PaymentDetails details, Guid by, DateTimeOffset now)
    {
        if (details.Amount <= 0 || details.Amount > Outstanding)
        {
            return null;
        }

        var payment = new Payment(Id, CompanyId, Currency, number, details, by, now);
        _payments.Add(payment);
        UpdatedAt = now;
        return payment;
    }

    /// <summary>
    /// Raises the tax invoice. Allowed once, and only when the advance is received or a credit
    /// exception is approved.
    /// </summary>
    public TaxInvoice? RaiseInvoice(string number, InvoiceFigures figures, Guid by, DateOnly today, DateTimeOffset now)
    {
        if (Invoice is not null || Clearance is null || figures.Total != TotalAmount)
        {
            return null;
        }

        Invoice = new TaxInvoice(Id, number, figures, Currency, by, today, now);
        UpdatedAt = now;
        return Invoice;
    }

    /// <summary>Takes an amount, with tax, off the invoice. The date is on or after the invoice date.</summary>
    /// <returns>Null when there is no invoice, or the amount is not positive or would credit more than the invoice total.</returns>
    public CreditNote? IssueCreditNote(string number, decimal amount, DateOnly issuedOn, CreditNoteReason reason, string? notes, Guid by, DateTimeOffset now)
    {
        var note = Invoice?.AddCreditNote(number, amount, issuedOn, reason, notes, by, now);
        if (note is not null)
        {
            UpdatedAt = now;
        }

        return note;
    }

    /// <summary>Lets the audit be scheduled before the advance is paid. Allowed once, and only while the advance is due.</summary>
    public bool ApproveCredit(string reason, DateOnly payBy, StoredDocument? document, Guid by, DateOnly today, DateTimeOffset now)
    {
        if (Credit is not null || AdvanceReceived)
        {
            return false;
        }

        Credit = new CreditException(Id, AdvanceDue, reason, payBy, document, by, today, now);
        UpdatedAt = now;
        return true;
    }
}

/// <summary>A receipt: money received from a client against a proforma.</summary>
public sealed class Payment
{
    public const int ReferenceMaxLength = 60;

    private Payment()
    {
    }

    internal Payment(Guid proformaId, Guid companyId, string currency, string number, PaymentDetails details, Guid by, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        ProformaId = proformaId;
        CompanyId = companyId;
        Currency = currency;
        Number = number;
        Amount = details.Amount;
        ReceivedOn = details.ReceivedOn;
        Mode = details.Mode;
        Reference = details.Reference.Trim();
        BankAccount = details.BankAccount;
        AdviceFileId = details.Advice?.FileId;
        AdviceFileName = details.Advice?.FileName;
        RecordedBy = by;
        RecordedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>For people: RC-2026-27-014. The year is that of the day the money arrived.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid ProformaId { get; private set; }

    public Guid CompanyId { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public DateOnly ReceivedOn { get; private set; }

    public PaymentMode Mode { get; private set; }

    /// <summary>The UTR or other bank reference. No two receipts share one.</summary>
    public string Reference { get; private set; } = string.Empty;

    /// <summary>The name of the organisation's account the money arrived in, as it was then.</summary>
    public string BankAccount { get; private set; } = string.Empty;

    public Guid? AdviceFileId { get; private set; }

    public string? AdviceFileName { get; private set; }

    public Guid RecordedBy { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public static string NumberFor(string financialYear, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"RC-{financialYear}-{sequence:D3}");
}

/// <summary>Finance's approval to schedule an audit before the advance is paid (SRS FR-FIN-03).</summary>
public sealed class CreditException
{
    public const int ReasonMaxLength = 500;

    private CreditException()
    {
    }

    internal CreditException(
        Guid proformaId, decimal amount, string reason, DateOnly payBy, StoredDocument? document, Guid by, DateOnly today, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        ProformaId = proformaId;
        Amount = amount;
        Reason = reason.Trim();
        PayBy = payBy;
        FileId = document?.FileId;
        FileName = document?.FileName;
        ApprovedBy = by;
        ApprovedOn = today;
        ApprovedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid ProformaId { get; private set; }

    /// <summary>The advance that was still due when the exception was approved.</summary>
    public decimal Amount { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    /// <summary>The day the client has promised to pay by.</summary>
    public DateOnly PayBy { get; private set; }

    /// <summary>The purchase order or approval, when one was uploaded.</summary>
    public Guid? FileId { get; private set; }

    public string? FileName { get; private set; }

    public Guid ApprovedBy { get; private set; }

    public DateOnly ApprovedOn { get; private set; }

    public DateTimeOffset ApprovedAt { get; private set; }
}
