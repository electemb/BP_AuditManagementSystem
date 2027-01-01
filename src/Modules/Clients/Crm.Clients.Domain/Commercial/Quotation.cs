namespace Crm.Clients.Domain.Commercial;

public enum QuotationStatus
{
    Draft = 0,
    Sent = 1,

    /// <summary>A revision was made after the client first saw the quotation.</summary>
    Negotiation = 2,
    Accepted = 3,
    Rejected = 4,
}

public enum DiscountApproval
{
    NotNeeded = 0,

    /// <summary>The discount is above the limit, so an Admin must approve it before the quotation goes out.</summary>
    Needed = 1,
    Approved = 2,
}

/// <summary>How GST applies, decided when the quotation is made.</summary>
public enum TaxTreatment
{
    /// <summary>Quoted in dollars to a client abroad: export under LUT, no tax.</summary>
    Export = 0,

    /// <summary>The client is in the organisation's own state: CGST and SGST, half each.</summary>
    IntraState = 1,

    /// <summary>The client is in another Indian state: IGST.</summary>
    InterState = 2,
}

/// <summary>What Sales enters on the quotation form.</summary>
public sealed record QuotationTerms(
    DateOnly QuotedOn,
    DateOnly ValidUntil,
    IReadOnlyList<FeeLine> Lines,
    decimal DiscountPercent,
    string? DiscountReason,
    string? Note);

/// <summary>What a quotation is made for, fixed when it is created.</summary>
public sealed record QuotationSubject(
    Guid EnrollmentId,
    Guid CompanyId,
    Guid FacilityId,
    string SchemeCode,
    string Currency,
    TaxTreatment TaxTreatment,
    decimal TaxRatePercent,
    Guid? OwnerId);

/// <summary>
/// A priced offer for one approved enrollment (SRS FR-QT-01 to 03). It is edited freely as a
/// draft; after it is sent, every change is a numbered revision kept in its history.
/// </summary>
public sealed class Quotation
{
    public const int NumberMaxLength = 24;
    public const int ItemMaxLength = 200;
    public const int ReasonMaxLength = 500;
    public const int NoteMaxLength = 2000;
    public const int SentToMaxLength = 1000;
    public const decimal MaxDiscountPercent = 50m;

    private readonly List<QuotationLine> _lines = [];
    private readonly List<QuotationRevision> _revisions = [];

    private Quotation()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For people: QT-2026-27-014.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid EnrollmentId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid FacilityId { get; private set; }

    public string SchemeCode { get; private set; } = string.Empty;

    public string Currency { get; private set; } = string.Empty;

    public TaxTreatment TaxTreatment { get; private set; }

    /// <summary>The GST rate when the quotation was made. Zero for an export.</summary>
    public decimal TaxRatePercent { get; private set; }

    public Guid? OwnerId { get; private set; }

    public int Revision { get; private set; }

    public DateOnly QuotedOn { get; private set; }

    public DateOnly ValidUntil { get; private set; }

    public QuotationStatus Status { get; private set; }

    public decimal DiscountPercent { get; private set; }

    public string? DiscountReason { get; private set; }

    public DiscountApproval DiscountApproval { get; private set; }

    public Guid? DiscountApprovedBy { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public string? SentChannel { get; private set; }

    /// <summary>The names of the contacts it was sent to.</summary>
    public string? SentTo { get; private set; }

    public string? SentMessage { get; private set; }

    public string? RejectedReason { get; private set; }

    public DateOnly? AcceptedOn { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<QuotationLine> Lines => _lines;

    public IReadOnlyList<QuotationRevision> Revisions => _revisions;

    public decimal Subtotal => _lines.Sum(l => l.Amount);

    /// <summary>The fee after the discount and before tax, in whole rupees or dollars.</summary>
    public decimal Net => Round(Subtotal * (1 - (DiscountPercent / 100m)));

    public decimal Tax => TaxTreatment == TaxTreatment.Export ? 0m : Round(Net * TaxRatePercent / 100m);

    public decimal Total => Net + Tax;

    /// <summary>The audit's length, which is the quantity of the first fee.</summary>
    public decimal ManDays => _lines.Count == 0 ? 0m : _lines.OrderBy(l => l.Position).First().Quantity;

    public bool IsOpen => Status is QuotationStatus.Sent or QuotationStatus.Negotiation;

    /// <summary>Counts against the one-quotation-per-enrollment rule.</summary>
    public bool IsLive => Status != QuotationStatus.Rejected;

    public static string NumberFor(string financialYear, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"QT-{financialYear}-{sequence:D3}");

    public static TaxTreatment TreatmentFor(string currency, string? clientState, string organisationState)
    {
        if (currency == Currencies.Dollar)
        {
            return TaxTreatment.Export;
        }

        return string.Equals(clientState?.Trim(), organisationState.Trim(), StringComparison.OrdinalIgnoreCase)
            ? TaxTreatment.IntraState
            : TaxTreatment.InterState;
    }

    public static Quotation Create(
        string number, QuotationSubject subject, QuotationTerms terms, decimal discountLimit, Guid by, DateTimeOffset now)
    {
        var quotation = new Quotation
        {
            Id = Guid.CreateVersion7(now),
            Number = number,
            EnrollmentId = subject.EnrollmentId,
            CompanyId = subject.CompanyId,
            FacilityId = subject.FacilityId,
            SchemeCode = subject.SchemeCode,
            Currency = subject.Currency,
            TaxTreatment = subject.TaxTreatment,
            TaxRatePercent = subject.TaxTreatment == TaxTreatment.Export ? 0m : subject.TaxRatePercent,
            OwnerId = subject.OwnerId,
            Revision = 1,
            Status = QuotationStatus.Draft,
            CreatedBy = by,
            CreatedAt = now,
        };
        quotation.Apply(terms, discountLimit, now);
        quotation._revisions.Add(new QuotationRevision(quotation.Id, 1, now, by, Clean(terms.Note), quotation.Net));
        return quotation;
    }

    public bool IsExpired(DateOnly today) => IsOpen && ValidUntil < today;

    /// <summary>Changes a draft in place. Returns false once the quotation has been sent.</summary>
    public bool Edit(QuotationTerms terms, decimal discountLimit, DateTimeOffset now)
    {
        if (Status != QuotationStatus.Draft)
        {
            return false;
        }

        Apply(terms, discountLimit, now);
        _revisions.OrderBy(r => r.Revision).Last().Restate(Clean(terms.Note), Net);
        return true;
    }

    /// <summary>Makes the next revision of a quotation the client has seen, and keeps the earlier one in the history.</summary>
    public bool Revise(QuotationTerms terms, decimal discountLimit, Guid by, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return false;
        }

        Apply(terms, discountLimit, now);
        Revision++;
        Status = QuotationStatus.Negotiation;
        _revisions.Add(new QuotationRevision(Id, Revision, now, by, Clean(terms.Note), Net));
        return true;
    }

    public bool ApproveDiscount(Guid by, DateTimeOffset now)
    {
        if (DiscountApproval != DiscountApproval.Needed || Status is QuotationStatus.Accepted or QuotationStatus.Rejected)
        {
            return false;
        }

        DiscountApproval = DiscountApproval.Approved;
        DiscountApprovedBy = by;
        UpdatedAt = now;
        return true;
    }

    /// <summary>Records that a draft went to the client. Refused while a discount waits for approval.</summary>
    public bool Send(string channel, string sentTo, string? message, DateTimeOffset now)
    {
        if (Status != QuotationStatus.Draft || DiscountApproval == DiscountApproval.Needed)
        {
            return false;
        }

        Status = Revision > 1 ? QuotationStatus.Negotiation : QuotationStatus.Sent;
        SentAt = now;
        SentChannel = channel;
        SentTo = sentTo;
        SentMessage = Clean(message);
        UpdatedAt = now;
        return true;
    }

    public bool Reject(string reason, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return false;
        }

        Status = QuotationStatus.Rejected;
        RejectedReason = reason.Trim();
        UpdatedAt = now;
        return true;
    }

    /// <summary>The client signed the agreement, so nothing on the quotation changes again.</summary>
    public bool Accept(DateOnly on, DateTimeOffset now)
    {
        if (!IsOpen || DiscountApproval == DiscountApproval.Needed)
        {
            return false;
        }

        Status = QuotationStatus.Accepted;
        AcceptedOn = on;
        UpdatedAt = now;
        return true;
    }

    private static decimal Round(decimal amount) => Math.Round(amount, 0, MidpointRounding.AwayFromZero);

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private void Apply(QuotationTerms terms, decimal discountLimit, DateTimeOffset now)
    {
        QuotedOn = terms.QuotedOn;
        ValidUntil = terms.ValidUntil;
        DiscountPercent = terms.DiscountPercent;
        DiscountReason = terms.DiscountPercent > 0 ? Clean(terms.DiscountReason) : null;
        DiscountApproval = terms.DiscountPercent > discountLimit ? DiscountApproval.Needed : DiscountApproval.NotNeeded;
        DiscountApprovedBy = null;
        _lines.Clear();
        _lines.AddRange(terms.Lines.Select((line, index) => new QuotationLine(Id, index + 1, line, now)));
        UpdatedAt = now;
    }
}

public sealed class QuotationLine
{
    private QuotationLine()
    {
    }

    internal QuotationLine(Guid quotationId, int position, FeeLine fee, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        QuotationId = quotationId;
        Position = position;
        Item = fee.Item.Trim();
        Quantity = fee.Quantity;
        Rate = fee.Rate;
    }

    public Guid Id { get; private set; }

    public Guid QuotationId { get; private set; }

    public int Position { get; private set; }

    public string Item { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal Rate { get; private set; }

    public decimal Amount => Quantity * Rate;
}

/// <summary>One entry of the quotation's history: who made which revision, and what it came to before tax.</summary>
public sealed class QuotationRevision
{
    private QuotationRevision()
    {
    }

    internal QuotationRevision(Guid quotationId, int revision, DateTimeOffset at, Guid by, string? note, decimal netAmount)
    {
        Id = Guid.CreateVersion7(at);
        QuotationId = quotationId;
        Revision = revision;
        MadeAt = at;
        MadeBy = by;
        Note = note;
        NetAmount = netAmount;
    }

    public Guid Id { get; private set; }

    public Guid QuotationId { get; private set; }

    public int Revision { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public Guid MadeBy { get; private set; }

    /// <summary>The note for the client on the first revision, and what changed on later ones.</summary>
    public string? Note { get; private set; }

    public decimal NetAmount { get; private set; }

    internal void Restate(string? note, decimal netAmount)
    {
        Note = note;
        NetAmount = netAmount;
    }
}
