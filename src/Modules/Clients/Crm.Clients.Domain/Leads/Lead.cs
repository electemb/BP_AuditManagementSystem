namespace Crm.Clients.Domain.Leads;

public enum LeadStage
{
    New = 1,
    Contacted = 2,
    Qualified = 3,

    /// <summary>Set only when an enrollment is created from the lead.</summary>
    Converted = 4,
    Lost = 5,
}

/// <summary>What a person fills in about an enquiry.</summary>
public sealed record LeadDetails(
    string BusinessName,
    string? SchemeCode,
    string? Source,
    string? Country,
    string? City,
    int? Workers,
    decimal? EstimatedValue,
    string? ContactName,
    string? JobTitle,
    string Phone,
    string? Email,
    Guid? OwnerId,
    string? Notes);

/// <summary>An enquiry, from first contact until it becomes an enrollment or is lost.</summary>
public sealed class Lead
{
    /// <summary>The privacy notice the contact agreed to when the lead was recorded.</summary>
    public const string PrivacyNoticeVersion = "v2.1";
    public const int NameMaxLength = 200;
    public const int ShortTextMaxLength = 100;
    public const int NotesMaxLength = 2000;

    private readonly List<LeadActivity> _activities = [];

    private Lead()
    {
    }

    public Guid Id { get; private set; }

    public string BusinessName { get; private set; } = string.Empty;

    public string? SchemeCode { get; private set; }

    public string? Source { get; private set; }

    public string? Country { get; private set; }

    public string? City { get; private set; }

    public int? Workers { get; private set; }

    public decimal? EstimatedValue { get; private set; }

    public string? ContactName { get; private set; }

    public string? JobTitle { get; private set; }

    public string Phone { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public Guid? OwnerId { get; private set; }

    public LeadStage Stage { get; private set; }

    public string? LostReason { get; private set; }

    /// <summary>Null once the lead is lost: nothing more is promised.</summary>
    public DateOnly? NextFollowUpOn { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset ConsentAt { get; private set; }

    public Guid ConsentRecordedBy { get; private set; }

    public string ConsentNoticeVersion { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<LeadActivity> Activities => _activities;

    public static Lead Create(
        LeadDetails details, LeadStage stage, string? lostReason, DateOnly? nextFollowUpOn, Guid recordedBy, DateTimeOffset now)
    {
        var lead = new Lead
        {
            Id = Guid.CreateVersion7(now),
            ConsentAt = now,
            ConsentRecordedBy = recordedBy,
            ConsentNoticeVersion = PrivacyNoticeVersion,
            CreatedAt = now,
        };
        lead.Update(details, stage, lostReason, nextFollowUpOn, now);
        return lead;
    }

    public void Update(LeadDetails details, LeadStage stage, string? lostReason, DateOnly? nextFollowUpOn, DateTimeOffset now)
    {
        BusinessName = details.BusinessName.Trim();
        SchemeCode = Clean(details.SchemeCode);
        Source = Clean(details.Source);
        Country = Clean(details.Country);
        City = Clean(details.City);
        Workers = details.Workers;
        EstimatedValue = details.EstimatedValue;
        ContactName = Clean(details.ContactName);
        JobTitle = Clean(details.JobTitle);
        Phone = details.Phone.Trim();
        Email = Clean(details.Email);
        OwnerId = details.OwnerId;
        Notes = Clean(details.Notes);
        NextFollowUpOn = nextFollowUpOn;
        MoveTo(stage, lostReason, now);
    }

    /// <summary>Changes the stage. A lost lead keeps its reason and drops its follow-up date.</summary>
    public void MoveTo(LeadStage stage, string? lostReason, DateTimeOffset now)
    {
        Stage = stage;
        if (stage == LeadStage.Lost)
        {
            LostReason = Clean(lostReason) ?? LostReason;
            NextFollowUpOn = null;
        }
        else
        {
            LostReason = null;
        }

        UpdatedAt = now;
    }

    /// <summary>An enrollment was created from this lead, so nothing more is to be followed up.</summary>
    public void MarkConverted(DateTimeOffset now)
    {
        MoveTo(LeadStage.Converted, null, now);
        NextFollowUpOn = null;
    }

    /// <summary>The enrollment made from this lead was deleted, so the lead is open again.</summary>
    public void ReopenAfterEnrollmentRemoved(DateTimeOffset now)
    {
        if (Stage == LeadStage.Converted)
        {
            MoveTo(LeadStage.Qualified, null, now);
        }
    }

    public void SetFollowUp(DateOnly nextFollowUpOn, DateTimeOffset now)
    {
        NextFollowUpOn = nextFollowUpOn;
        UpdatedAt = now;
    }

    public void AssignTo(Guid? ownerId, DateTimeOffset now)
    {
        OwnerId = ownerId;
        UpdatedAt = now;
    }

    public LeadActivity LogActivity(LeadActivityType type, DateOnly occurredOn, string summary, Guid recordedBy, DateTimeOffset now)
    {
        var activity = new LeadActivity(Id, type, occurredOn, summary.Trim(), recordedBy, now);
        _activities.Add(activity);
        UpdatedAt = now;
        return activity;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum LeadActivityType
{
    Call = 1,
    Meeting = 2,
    Note = 3,
}

/// <summary>A call, meeting or note on a lead. Never edited once written.</summary>
public sealed class LeadActivity
{
    public const int SummaryMaxLength = 2000;

    private LeadActivity()
    {
    }

    internal LeadActivity(Guid leadId, LeadActivityType type, DateOnly occurredOn, string summary, Guid recordedBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        LeadId = leadId;
        Type = type;
        OccurredOn = occurredOn;
        Summary = summary;
        RecordedBy = recordedBy;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid LeadId { get; private set; }

    public LeadActivityType Type { get; private set; }

    public DateOnly OccurredOn { get; private set; }

    public string Summary { get; private set; } = string.Empty;

    public Guid RecordedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
