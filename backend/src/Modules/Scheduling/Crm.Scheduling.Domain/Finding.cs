namespace Crm.Scheduling.Domain;

public enum FindingStatus
{
    /// <summary>The facility has still to answer on the portal.</summary>
    Open,

    /// <summary>The facility has answered on the portal, and the answer is being checked there.</summary>
    Submitted,
    Closed,
}

/// <summary>What is written down of a finding. The full text stays on the portal.</summary>
/// <param name="Severity">One of the severities of the scheme.</param>
public sealed record FindingContent(string Reference, string Title, string Severity, DateOnly DueOn);

/// <summary>
/// A finding of an audit, followed until the portal shows it as closed (SRS FR-NC-01, FR-NC-04).
/// Overdue is not a status of its own: it is worked out from the due date.
/// </summary>
public sealed class Finding
{
    public const int NumberMaxLength = 24;
    public const int ReferenceMaxLength = 80;
    public const int TitleMaxLength = 90;
    public const int SeverityMaxLength = 40;

    private Finding()
    {
    }

    public Finding(Guid auditId, string number, FindingContent content, DateOnly raisedOn, Guid changedBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        AuditId = auditId;
        Number = number;
        RaisedOn = raisedOn;
        CreatedAt = now;
        Change(content, changedBy, now);
    }

    public Guid Id { get; private set; }

    public Guid AuditId { get; private set; }

    /// <summary>For example FD-0001.</summary>
    public string Number { get; private set; } = string.Empty;

    /// <summary>What the portal calls it. Used once for an audit.</summary>
    public string Reference { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Severity { get; private set; } = string.Empty;

    /// <summary>The day it was added here.</summary>
    public DateOnly RaisedOn { get; private set; }

    public DateOnly DueOn { get; private set; }

    public FindingStatus Status { get; private set; }

    public DateOnly? ClosedOn { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static string NumberFor(int sequence) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"FD-{sequence:D4}");

    /// <summary>The due date itself is still in time.</summary>
    public bool IsOverdue(DateOnly today) => Status != FindingStatus.Closed && DueOn < today;

    public void Change(FindingContent content, Guid changedBy, DateTimeOffset now)
    {
        Reference = content.Reference.Trim();
        Title = content.Title.Trim();
        Severity = content.Severity;
        DueOn = content.DueOn;
        Touch(changedBy, now);
    }

    /// <summary>
    /// Follows the portal: an open finding is submitted, one that is not closed can be closed, and a closed one can be opened again.
    /// </summary>
    public bool MoveTo(FindingStatus status, DateOnly today, Guid changedBy, DateTimeOffset now)
    {
        var allowed = status switch
        {
            FindingStatus.Submitted => Status == FindingStatus.Open,
            FindingStatus.Closed => Status != FindingStatus.Closed,
            _ => Status == FindingStatus.Closed,
        };
        if (!allowed)
        {
            return false;
        }

        Status = status;
        ClosedOn = status == FindingStatus.Closed ? today : null;
        Touch(changedBy, now);
        return true;
    }

    private void Touch(Guid changedBy, DateTimeOffset now)
    {
        UpdatedBy = changedBy;
        UpdatedAt = now;
    }
}
