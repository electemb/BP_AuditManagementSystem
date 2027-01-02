namespace Crm.Scheduling.Domain;

public enum OfferStatus
{
    /// <summary>Waiting for the auditor's reply.</summary>
    Offered,
    Accepted,
    Declined,

    /// <summary>Not answered in time.</summary>
    Expired,
    Withdrawn,
}

/// <summary>
/// A request to one auditor to take one audit (SRS FR-SCH-07). An audit has at most one offer
/// waiting for a reply. An accepted offer is what gives the audit to the auditor, and fixes the fee.
/// </summary>
public sealed class Offer
{
    public const int NumberMaxLength = 16;
    public const int NoteMaxLength = 1000;
    public const int ReasonMaxLength = 500;
    public const int ChannelMaxLength = 20;
    public const string Currency = "INR";
    /// <summary>The ways an offer can be sent from the system.</summary>
    public static readonly IReadOnlyList<string> SendChannels = ["In-app", "Email", "WhatsApp"];

    /// <summary>How an auditor answers: signed in to this application.</summary>
    public const string InAppReply = "In-app";

    /// <summary>The reason kept when an auditor answers that they have a conflict of interest.</summary>
    public const string ConflictReason = "Conflict of interest";

    /// <summary>Reasons that need the auditor to say more.</summary>
    public static readonly IReadOnlyList<string> ReasonsNeedingDetails = [ConflictReason, "Other"];

    public static readonly IReadOnlyList<string> DeclineReasons =
        ["Not available", "Already travelling that week", "Too far", "Fee too low", "Conflict of interest", "Other"];

    public static readonly IReadOnlyList<int> ExpiryChoices = [24, 48, 72];

    private Offer()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For example OF-0001.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid AuditId { get; private set; }

    public Guid AuditorId { get; private set; }

    /// <summary>What an external auditor is paid. Zero for an employee.</summary>
    public decimal Fee { get; private set; }

    public OfferStatus Status { get; private set; }

    public DateOnly SentOn { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public string? Note { get; private set; }

    /// <summary>How the offer was sent, in the order used. Empty until it is sent.</summary>
    public List<string> SentBy { get; private set; } = [];

    /// <summary>How the auditor answered or agreed.</summary>
    public string? ReplyChannel { get; private set; }

    /// <summary>Why it was declined or withdrawn.</summary>
    public string? Reason { get; private set; }

    /// <summary>The auditor said they have no tie to the client when they accepted.</summary>
    public bool ConflictConfirmed { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsOpen => Status == OfferStatus.Offered;

    public static string NumberFor(int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"OF-{sequence:D4}");

    public static Offer Create(
        string number, Guid auditId, Guid auditorId, decimal fee, int expiresInHours, IEnumerable<string> channels, string? note,
        Guid createdBy, DateOnly today, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(),
            Number = number,
            AuditId = auditId,
            AuditorId = auditorId,
            Fee = fee,
            Status = OfferStatus.Offered,
            SentOn = today,
            ExpiresAt = now.AddHours(expiresInHours),
            SentBy = [.. SendChannels.Where(channels.Contains)],
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedBy = createdBy,
            CreatedAt = now,
        };

    public bool Accept(string channel, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return false;
        }

        Status = OfferStatus.Accepted;
        ReplyChannel = channel;
        ConflictConfirmed = true;
        RespondedAt = now;
        return true;
    }

    public bool Decline(string channel, string reason, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return false;
        }

        Status = OfferStatus.Declined;
        ReplyChannel = channel;
        Reason = reason.Trim();
        RespondedAt = now;
        return true;
    }

    /// <summary>Takes back an offer that is waiting, or an accepted one when the auditor is removed from the audit.</summary>
    public bool Withdraw(string? reason, DateTimeOffset now)
    {
        if (Status is not (OfferStatus.Offered or OfferStatus.Accepted))
        {
            return false;
        }

        Status = OfferStatus.Withdrawn;
        Reason = string.IsNullOrWhiteSpace(reason) ? Reason : reason.Trim();
        RespondedAt = now;
        return true;
    }

    /// <summary>Closes an offer that was not answered in time.</summary>
    public bool ExpireIfDue(DateTimeOffset now)
    {
        if (!IsOpen || ExpiresAt > now)
        {
            return false;
        }

        Status = OfferStatus.Expired;
        RespondedAt = now;
        return true;
    }
}

/// <summary>The rules an administrator sets for allocation. One row.</summary>
public sealed class AllocationSettings
{
    public const int SingletonId = 1;
    public const int DefaultRotationMonths = 24;
    public const int DefaultOfferExpiryHours = 48;
    public const int MaxRotationMonths = 120;
    public const int MaxOfferExpiryHours = 720;
    public const int DefaultCheckInRadiusMetres = 500;
    public const int MinCheckInRadiusMetres = 50;
    public const int MaxCheckInRadiusMetres = 50_000;

    private AllocationSettings()
    {
    }

    public int Id { get; private set; }

    /// <summary>An auditor cannot return to the same client within this many months. Zero turns the rule off.</summary>
    public int RotationMonths { get; private set; }

    /// <summary>The reply time first offered when an offer is written.</summary>
    public int OfferExpiryHours { get; private set; }

    /// <summary>A check-in further than this from the facility pin is flagged.</summary>
    public int CheckInRadiusMetres { get; private set; } = DefaultCheckInRadiusMetres;

    public Guid? UpdatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public static AllocationSettings Default() => new()
    {
        Id = SingletonId,
        RotationMonths = DefaultRotationMonths,
        OfferExpiryHours = DefaultOfferExpiryHours,
        CheckInRadiusMetres = DefaultCheckInRadiusMetres,
    };

    public void Change(int rotationMonths, int offerExpiryHours, int checkInRadiusMetres, Guid changedBy, DateTimeOffset now)
    {
        RotationMonths = rotationMonths;
        OfferExpiryHours = offerExpiryHours;
        CheckInRadiusMetres = checkInRadiusMetres;
        UpdatedBy = changedBy;
        UpdatedAt = now;
    }
}
