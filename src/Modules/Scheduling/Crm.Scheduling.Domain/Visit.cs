namespace Crm.Scheduling.Domain;

/// <summary>A point on the map, as a phone reports it.</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    private const double MetresPerDegree = 111_320;

    /// <summary>The distance to another point in whole metres. Exact enough for the few kilometres that matter at a check-in.</summary>
    public int MetresTo(GeoPoint other)
    {
        var east = (other.Longitude - Longitude) * Math.Cos(Latitude * Math.PI / 180) * MetresPerDegree;
        var north = (other.Latitude - Latitude) * MetresPerDegree;
        return (int)Math.Min(int.MaxValue, Math.Round(Math.Sqrt((east * east) + (north * north))));
    }
}

/// <summary>Where a phone was when the auditor checked in or out, and how far that is from the facility pin.</summary>
/// <param name="DistanceMetres">Null when the facility has no pin to measure from.</param>
public sealed record VisitPosition(GeoPoint Point, int? DistanceMetres);

/// <summary>
/// The auditor's time at the facility for one audit (SRS FR-VIS-01 to 04). It starts with a
/// check-in from the auditor's phone, or with the office confirming the arrival when there was no signal.
/// </summary>
public sealed class Visit
{
    public const int ReasonMaxLength = 500;

    private Visit()
    {
    }

    public Guid Id { get; private set; }

    public Guid AuditId { get; private set; }

    public Guid AuditorId { get; private set; }

    public DateTimeOffset CheckInAt { get; private set; }

    public double? CheckInLatitude { get; private set; }

    public double? CheckInLongitude { get; private set; }

    /// <summary>From the facility pin to where the phone was. Null for a manual visit, or a facility without a pin.</summary>
    public int? DistanceMetres { get; private set; }

    /// <summary>The office confirmed the arrival, because the auditor could not check in.</summary>
    public bool Manual { get; private set; }

    public string? ManualReason { get; private set; }

    /// <summary>The user who checked in or confirmed the arrival.</summary>
    public Guid RecordedBy { get; private set; }

    public DateTimeOffset? CheckOutAt { get; private set; }

    public double? CheckOutLatitude { get; private set; }

    public double? CheckOutLongitude { get; private set; }

    public int? CheckOutDistanceMetres { get; private set; }

    public Guid? CheckOutBy { get; private set; }

    /// <summary>Why the office confirmed the end of fieldwork for the auditor.</summary>
    public string? CheckOutReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool OnSite => CheckOutAt is null;

    public static Visit ByPhone(Guid auditId, Guid auditorId, VisitPosition position, Guid userId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        AuditId = auditId,
        AuditorId = auditorId,
        CheckInAt = now,
        CheckInLatitude = position.Point.Latitude,
        CheckInLongitude = position.Point.Longitude,
        DistanceMetres = position.DistanceMetres,
        RecordedBy = userId,
        CreatedAt = now,
    };

    public static Visit ConfirmedByOffice(Guid auditId, Guid auditorId, DateTimeOffset arrivedAt, string reason, Guid userId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        AuditId = auditId,
        AuditorId = auditorId,
        CheckInAt = arrivedAt,
        Manual = true,
        ManualReason = reason,
        RecordedBy = userId,
        CreatedAt = now,
    };

    /// <summary>Whether the check-in is further from the pin than allowed.</summary>
    public bool IsOutside(int radiusMetres) => DistanceMetres > radiusMetres;

    /// <summary>The auditor leaves, from their phone.</summary>
    public bool CheckOut(VisitPosition position, Guid userId, DateTimeOffset now)
    {
        if (!OnSite)
        {
            return false;
        }

        CheckOutAt = now;
        CheckOutLatitude = position.Point.Latitude;
        CheckOutLongitude = position.Point.Longitude;
        CheckOutDistanceMetres = position.DistanceMetres;
        CheckOutBy = userId;
        return true;
    }

    /// <summary>The office confirms the auditor has left.</summary>
    public bool CheckOutByOffice(string reason, Guid userId, DateTimeOffset now)
    {
        if (!OnSite)
        {
            return false;
        }

        CheckOutAt = now;
        CheckOutBy = userId;
        CheckOutReason = reason;
        return true;
    }

    /// <summary>Calendar days from arrival to leaving, counting both. Null while the auditor is on site.</summary>
    public int? DaysOnSite(TimeSpan businessOffset) => CheckOutAt is { } left
        ? DateOnly.FromDateTime(left.ToOffset(businessOffset).DateTime).DayNumber - DateOnly.FromDateTime(CheckInAt.ToOffset(businessOffset).DateTime).DayNumber + 1
        : null;
}

public enum ExpenseType
{
    Travel,
    Food,
    Lodging,
}

public enum ExpenseStatus
{
    /// <summary>Waiting for Operations.</summary>
    Submitted,
    Approved,
    Rejected,
}

/// <summary>What the auditor spent and how far they travelled, when the claim is for travel.</summary>
public sealed record ExpenseDetails(
    ExpenseType Type, DateOnly SpentOn, decimal Amount, string Description, string? From, string? To, decimal? Kilometres);

/// <summary>Something an auditor paid for on a visit and claims back, with its receipt (SRS FR-VIS-05, 06).</summary>
public sealed class Expense
{
    public const int NumberMaxLength = 16;
    public const int PlaceMaxLength = 120;
    public const int DescriptionMaxLength = 300;
    public const int ReasonMaxLength = 500;
    public const int FileNameMaxLength = 260;
    public const decimal MaxAmount = 1_000_000m;
    public const decimal MaxKilometres = 20_000m;
    public const string Currency = "INR";

    private Expense()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For example EX-0001.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid AuditId { get; private set; }

    public Guid AuditorId { get; private set; }

    public ExpenseType Type { get; private set; }

    public string? From { get; private set; }

    public string? To { get; private set; }

    public decimal? Kilometres { get; private set; }

    public DateOnly SpentOn { get; private set; }

    public decimal Amount { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public Guid ReceiptFileId { get; private set; }

    public string ReceiptFileName { get; private set; } = string.Empty;

    public ExpenseStatus Status { get; private set; }

    /// <summary>Why it was rejected.</summary>
    public string? Reason { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static string NumberFor(int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"EX-{sequence:D4}");

    public static Expense Submit(
        string number, Guid auditId, Guid auditorId, ExpenseDetails details, Guid receiptFileId, string receiptFileName, DateTimeOffset now)
    {
        var travel = details.Type == ExpenseType.Travel;
        return new Expense
        {
            Id = Guid.CreateVersion7(),
            Number = number,
            AuditId = auditId,
            AuditorId = auditorId,
            Type = details.Type,
            From = travel ? details.From : null,
            To = travel ? details.To : null,
            Kilometres = travel ? details.Kilometres : null,
            SpentOn = details.SpentOn,
            Amount = details.Amount,
            Description = details.Description,
            ReceiptFileId = receiptFileId,
            ReceiptFileName = receiptFileName,
            Status = ExpenseStatus.Submitted,
            CreatedAt = now,
        };
    }

    public bool Approve(Guid decidedBy, DateTimeOffset now) => Decide(ExpenseStatus.Approved, null, decidedBy, now);

    public bool Reject(string reason, Guid decidedBy, DateTimeOffset now) => Decide(ExpenseStatus.Rejected, reason, decidedBy, now);

    private bool Decide(ExpenseStatus status, string? reason, Guid decidedBy, DateTimeOffset now)
    {
        if (Status != ExpenseStatus.Submitted)
        {
            return false;
        }

        Status = status;
        Reason = reason;
        DecidedBy = decidedBy;
        DecidedAt = now;
        return true;
    }
}
