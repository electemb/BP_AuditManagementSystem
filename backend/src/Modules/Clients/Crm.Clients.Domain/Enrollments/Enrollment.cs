namespace Crm.Clients.Domain.Enrollments;

public enum EnrollmentStatus
{
    Draft = 0,
    Submitted = 1,
    UnderResearch = 2,
    OnHold = 3,
    Approved = 4,
    Rejected = 5,
}

/// <summary>How the request reached us.</summary>
public enum EnrollmentSource
{
    Lead = 0,
    ExistingClient = 1,
    ClientLink = 2,
}

/// <summary>The part of an enrollment that staff can edit until research starts.</summary>
public sealed record EnrollmentDetails(
    Guid FacilityId, string SchemeCode, Guid PayingCompanyId, Guid? OwnerId, EnrollmentSource Source, string? ScopeNotes);

/// <summary>What the client told us about timing. All of it is optional.</summary>
public sealed record EnrollmentPlan(
    DateOnly? PreferredFrom, DateOnly? PreferredTo, DateOnly? LastAuditOn, string? BuyerName, DateOnly? ReportNeededBy)
{
    public static readonly EnrollmentPlan None = new(null, null, null, null, null);
}

/// <summary>
/// A facility asking for an audit under one scheme (SRS FR-ENR-01 and FR-ENR-07).
/// Draft, then Submitted, then Under research, then Approved or Rejected. It can be put on hold
/// at any point before the decision and resumes where it stopped.
/// </summary>
public sealed class Enrollment
{
    public const int NumberMaxLength = 20;
    public const int NotesMaxLength = 2000;
    public const int ReasonMaxLength = 500;
    public const int BuyerMaxLength = 200;

    private readonly List<EnrollmentStatusChange> _history = [];

    private Enrollment()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For people: ENR-2027-0031.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid CompanyId { get; private set; }

    public Guid FacilityId { get; private set; }

    public string SchemeCode { get; private set; } = string.Empty;

    /// <summary>The client itself, or the brand that receives the invoice.</summary>
    public Guid PayingCompanyId { get; private set; }

    public Guid? OwnerId { get; private set; }

    public EnrollmentSource Source { get; private set; }

    /// <summary>The lead this came from, so deleting the enrollment can reopen it.</summary>
    public Guid? LeadId { get; private set; }

    public EnrollmentStatus Status { get; private set; }

    /// <summary>Where the enrollment returns to when it is resumed.</summary>
    public EnrollmentStatus? StatusBeforeHold { get; private set; }

    public string? HoldReason { get; private set; }

    public DateOnly? SubmittedOn { get; private set; }

    public string? ScopeNotes { get; private set; }

    public DateOnly? PreferredFrom { get; private set; }

    public DateOnly? PreferredTo { get; private set; }

    public DateOnly? LastAuditOn { get; private set; }

    public string? BuyerName { get; private set; }

    public DateOnly? ReportNeededBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<EnrollmentStatusChange> History => _history;

    /// <summary>The status that decides what may still change: the one before a hold, when on hold.</summary>
    public EnrollmentStatus EffectiveStatus => Status == EnrollmentStatus.OnHold ? StatusBeforeHold ?? Status : Status;

    /// <summary>Once research starts, the facility, scheme and paying party are fixed.</summary>
    public bool IsLocked => EffectiveStatus is not (EnrollmentStatus.Draft or EnrollmentStatus.Submitted);

    public bool CanBePutOnHold => Status is EnrollmentStatus.Draft or EnrollmentStatus.Submitted or EnrollmentStatus.UnderResearch;

    public static Enrollment Create(
        string number, Guid companyId, EnrollmentDetails details, EnrollmentPlan plan, Guid? leadId, Guid? createdBy, DateTimeOffset now)
    {
        var enrollment = new Enrollment
        {
            Id = Guid.CreateVersion7(now),
            Number = number,
            CompanyId = companyId,
            LeadId = leadId,
            Status = EnrollmentStatus.Draft,
            CreatedAt = now,
            PreferredFrom = plan.PreferredFrom,
            PreferredTo = plan.PreferredTo,
            LastAuditOn = plan.LastAuditOn,
            BuyerName = Clean(plan.BuyerName),
            ReportNeededBy = plan.ReportNeededBy,
        };
        enrollment.Apply(details, now);
        enrollment._history.Add(new EnrollmentStatusChange(enrollment.Id, null, EnrollmentStatus.Draft, null, createdBy, now));
        return enrollment;
    }

    /// <returns>False when research has started and the request tries to change a fixed part.</returns>
    public bool Update(EnrollmentDetails details, DateTimeOffset now)
    {
        if (IsLocked
            && (details.FacilityId != FacilityId
                || !string.Equals(details.SchemeCode, SchemeCode, StringComparison.OrdinalIgnoreCase)
                || details.PayingCompanyId != PayingCompanyId))
        {
            return false;
        }

        Apply(details, now);
        return true;
    }

    public bool Submit(Guid? by, DateOnly today, DateTimeOffset now)
    {
        if (Status != EnrollmentStatus.Draft)
        {
            return false;
        }

        SubmittedOn = today;
        MoveTo(EnrollmentStatus.Submitted, null, by, now);
        return true;
    }

    public bool PutOnHold(string reason, Guid by, DateTimeOffset now)
    {
        if (!CanBePutOnHold)
        {
            return false;
        }

        StatusBeforeHold = Status;
        HoldReason = reason.Trim();
        MoveTo(EnrollmentStatus.OnHold, HoldReason, by, now);
        return true;
    }

    public bool Resume(Guid by, DateTimeOffset now)
    {
        if (Status != EnrollmentStatus.OnHold)
        {
            return false;
        }

        var back = StatusBeforeHold ?? EnrollmentStatus.Submitted;
        StatusBeforeHold = null;
        HoldReason = null;
        MoveTo(back, null, by, now);
        return true;
    }

    /// <summary>Operations begins the client research. From here the application is fixed.</summary>
    public bool StartResearch(Guid by, DateTimeOffset now)
    {
        if (Status != EnrollmentStatus.Submitted)
        {
            return false;
        }

        MoveTo(EnrollmentStatus.UnderResearch, null, by, now);
        return true;
    }

    /// <summary>The research decision closes the enrollment: approved for a quotation, or rejected.</summary>
    public bool Decide(bool approved, string? reason, Guid by, DateTimeOffset now)
    {
        if (Status != EnrollmentStatus.UnderResearch)
        {
            return false;
        }

        MoveTo(approved ? EnrollmentStatus.Approved : EnrollmentStatus.Rejected, Clean(reason), by, now);
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Apply(EnrollmentDetails details, DateTimeOffset now)
    {
        FacilityId = details.FacilityId;
        SchemeCode = details.SchemeCode.Trim().ToUpperInvariant();
        PayingCompanyId = details.PayingCompanyId;
        OwnerId = details.OwnerId;
        Source = details.Source;
        ScopeNotes = Clean(details.ScopeNotes);
        UpdatedAt = now;
    }

    private void MoveTo(EnrollmentStatus status, string? reason, Guid? by, DateTimeOffset now)
    {
        _history.Add(new EnrollmentStatusChange(Id, Status, status, reason, by, now));
        Status = status;
        UpdatedAt = now;
    }
}

/// <summary>One move between statuses: who, when and why. Never edited.</summary>
public sealed class EnrollmentStatusChange
{
    private EnrollmentStatusChange()
    {
    }

    internal EnrollmentStatusChange(
        Guid enrollmentId, EnrollmentStatus? from, EnrollmentStatus to, string? reason, Guid? changedBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        EnrollmentId = enrollmentId;
        From = from;
        To = to;
        Reason = reason;
        ChangedBy = changedBy;
        ChangedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid EnrollmentId { get; private set; }

    public EnrollmentStatus? From { get; private set; }

    public EnrollmentStatus To { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>Null when the client submitted the form themselves.</summary>
    public Guid? ChangedBy { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }
}
