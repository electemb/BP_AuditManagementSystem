namespace Crm.Scheduling.Domain;

public enum AuditEventKind
{
    ReadyToSchedule,
    Scheduled,
    Rescheduled,

    /// <summary>The auditor was taken off, so another has to be found.</summary>
    Reassigned,
    InProgress,
    FieldworkDone,
    UnderReview,
    Returned,
    ReviewApproved,
    SubmittedOnPortal,
    ReportReleased,
    FindingsOpen,
    Closed,
    Cancelled,
}

/// <summary>Who asked for an audit to be moved or called off, what it costs them, and why.</summary>
/// <param name="Charge">What the agreement allows to be charged, for Finance to bill. Null when nothing is.</param>
public sealed record AuditChangeTerms(string RequestedBy, decimal? Charge, string Reason);

/// <summary>
/// One step in the life of an audit. People who may not know a secret date can read this, so a
/// date is never written here: changes of the day are in <see cref="AuditScheduleChange"/>.
/// </summary>
public sealed class AuditEvent
{
    public const int DetailMaxLength = 500;
    public const int RequestedByMaxLength = 20;

    public static readonly IReadOnlyList<string> RescheduledBy = ["Client", "Auditor", "Consultancy"];

    public static readonly IReadOnlyList<string> CancelledBy = ["Client", "Consultancy", "Scheme"];

    private AuditEvent()
    {
    }

    internal AuditEvent(Guid auditId, AuditEventKind kind, string? detail, string? requestedBy, decimal? charge, DateTimeOffset at)
    {
        Id = Guid.CreateVersion7();
        AuditId = auditId;
        Kind = kind;
        Detail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
        RequestedBy = requestedBy;
        Charge = charge;
        At = at;
    }

    public Guid Id { get; private set; }

    public Guid AuditId { get; private set; }

    public AuditEventKind Kind { get; private set; }

    public string? Detail { get; private set; }

    /// <summary>Client, Auditor, Consultancy or Scheme. Only for a reschedule or a cancellation.</summary>
    public string? RequestedBy { get; private set; }

    public decimal? Charge { get; private set; }

    public DateTimeOffset At { get; private set; }
}
