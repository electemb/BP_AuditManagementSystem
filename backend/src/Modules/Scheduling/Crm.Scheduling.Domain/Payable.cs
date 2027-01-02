namespace Crm.Scheduling.Domain;

public enum PayableStatus
{
    /// <summary>Fieldwork is done. Operations has still to approve it.</summary>
    Raised,

    /// <summary>Finance can pay it.</summary>
    Approved,
    Paid,
}

/// <summary>How the money was sent. The same choices as for a payment received.</summary>
public enum PayoutMode
{
    Neft,
    Rtgs,
    Upi,
    Cheque,
}

/// <summary>What Finance records after paying at the bank.</summary>
public sealed record Payout(decimal TaxDeducted, DateOnly PaidOn, PayoutMode Mode, string Reference);

/// <summary>
/// What is owed to an auditor for one audit: the fee of the accepted offer and the approved expenses (SRS FR-PAY-01 to 04).
/// The expenses are fixed when Operations approves. Until then they follow the claims.
/// </summary>
public sealed class Payable
{
    public const int NumberMaxLength = 16;
    public const int ReferenceMaxLength = 60;
    public const string Currency = "INR";

    /// <summary>Only a suggestion. The accountant confirms the rate.</summary>
    public const decimal SuggestedTaxPercent = 10m;

    private Payable()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For example PY-0001.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid AuditId { get; private set; }

    public Guid AuditorId { get; private set; }

    /// <summary>The fee the auditor accepted. Zero for an employee.</summary>
    public decimal Fee { get; private set; }

    /// <summary>The approved expenses. Zero until the payable is approved.</summary>
    public decimal Expenses { get; private set; }

    public decimal TaxDeducted { get; private set; }

    /// <summary>The day the auditor left the site.</summary>
    public DateOnly RaisedOn { get; private set; }

    public PayableStatus Status { get; private set; }

    public Guid? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public Guid? PaidBy { get; private set; }

    public DateOnly? PaidOn { get; private set; }

    /// <summary>Null when nothing was owed.</summary>
    public PayoutMode? Mode { get; private set; }

    public string? Reference { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Goes up with each change, so an approval and a new claim at the same moment cannot both be kept.</summary>
    public int Version { get; private set; }

    public decimal SuggestedTax => Math.Round(Fee * SuggestedTaxPercent / 100m, 0, MidpointRounding.AwayFromZero);

    public static string NumberFor(int sequence) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"PY-{sequence:D4}");

    public static Payable Raise(string number, Guid auditId, Guid auditorId, decimal fee, DateOnly raisedOn, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Number = number,
        AuditId = auditId,
        AuditorId = auditorId,
        Fee = fee,
        RaisedOn = raisedOn,
        CreatedAt = now,
    };

    /// <summary>A claim was added for the audit.</summary>
    public void Mark() => Version++;

    /// <summary>Fixes the amount. When nothing is owed there is nothing for Finance to do, so it is settled at once.</summary>
    public bool Approve(decimal expenses, Guid by, DateOnly today, DateTimeOffset now)
    {
        if (Status != PayableStatus.Raised)
        {
            return false;
        }

        Expenses = expenses;
        ApprovedBy = by;
        ApprovedAt = now;
        Status = PayableStatus.Approved;
        if (Fee + Expenses == 0)
        {
            Status = PayableStatus.Paid;
            PaidOn = today;
        }

        Mark();
        return true;
    }

    public bool Pay(Payout payout, Guid by)
    {
        if (Status != PayableStatus.Approved)
        {
            return false;
        }

        TaxDeducted = payout.TaxDeducted;
        PaidOn = payout.PaidOn;
        Mode = payout.Mode;
        Reference = payout.Reference;
        PaidBy = by;
        Status = PayableStatus.Paid;
        Mark();
        return true;
    }
}
