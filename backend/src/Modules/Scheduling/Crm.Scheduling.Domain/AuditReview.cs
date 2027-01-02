namespace Crm.Scheduling.Domain;

/// <summary>Where the record of an audit is on the portal of its scheme. Added after fieldwork.</summary>
public sealed class PortalRecord
{
    public const int ReferenceMaxLength = 100;
    public const int LinkMaxLength = 500;

    private PortalRecord()
    {
    }

    public PortalRecord(Guid auditId, string reference, string link, Guid savedBy, DateTimeOffset now)
    {
        AuditId = auditId;
        CreatedAt = now;
        Update(reference, link, savedBy, now);
    }

    public Guid AuditId { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public string Link { get; private set; } = string.Empty;

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(string reference, string link, Guid savedBy, DateTimeOffset now)
    {
        Reference = reference.Trim();
        Link = link.Trim();
        UpdatedBy = savedBy;
        UpdatedAt = now;
    }

    /// <summary>A web address, without a user name or password in it. Portal passwords are never kept.</summary>
    public static bool IsLink(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.UserInfo.Length == 0;
}

public enum ReviewStatus
{
    InReview,
    Returned,
    Approved,
}

/// <param name="Note">What the sender wants the reviewer to know.</param>
public sealed record ReviewSubmission(Guid ReviewerId, string? Note, Guid? DraftFileId, string? DraftFileName);

/// <summary>
/// The internal check of an audit before it is submitted on the portal (SRS FR-REV-01 to 03).
/// An audit has one, which is sent again after a return. Earlier rounds are in the history of the audit.
/// </summary>
public sealed class AuditReview
{
    public const int NoteMaxLength = 1000;
    public const int FileNameMaxLength = 255;

    /// <summary>What the reviewer confirms before approving. All of them are needed.</summary>
    public static readonly IReadOnlyList<string> QualityChecks =
    [
        "The portal reference and facility details match",
        "Findings are supported by evidence on the portal",
        "Severity follows the scheme’s guidance",
        "Visit dates and man-days match the agreement",
        "The draft is complete and free of client pricing",
    ];

    private AuditReview()
    {
    }

    public AuditReview(Guid auditId, ReviewSubmission submission, Guid sentBy, DateTimeOffset now)
    {
        AuditId = auditId;
        Fill(submission, sentBy, now);
    }

    public Guid AuditId { get; private set; }

    /// <summary>The user asked to review, and after a decision the one who made it.</summary>
    public Guid ReviewerId { get; private set; }

    public ReviewStatus Status { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public Guid SentBy { get; private set; }

    public string? Note { get; private set; }

    public Guid? DraftFileId { get; private set; }

    public string? DraftFileName { get; private set; }

    public int TimesReturned { get; private set; }

    /// <summary>What needs to change after a return, or what the reviewer added when approving.</summary>
    public string? Comments { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Sends a returned audit again. The draft of the earlier round is out of date, so it is not kept.</summary>
    public bool SendAgain(ReviewSubmission submission, Guid sentBy, DateTimeOffset now)
    {
        if (Status != ReviewStatus.Returned)
        {
            return false;
        }

        Fill(submission, sentBy, now);
        return true;
    }

    public bool Approve(string? comments, Guid reviewerId, DateTimeOffset now) => Decide(ReviewStatus.Approved, comments, reviewerId, now);

    public bool Return(string reason, Guid reviewerId, DateTimeOffset now)
    {
        if (!Decide(ReviewStatus.Returned, reason, reviewerId, now))
        {
            return false;
        }

        TimesReturned++;
        return true;
    }

    private bool Decide(ReviewStatus status, string? comments, Guid reviewerId, DateTimeOffset now)
    {
        if (Status != ReviewStatus.InReview)
        {
            return false;
        }

        Status = status;
        Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        ReviewerId = reviewerId;
        DecidedAt = now;
        return true;
    }

    private void Fill(ReviewSubmission submission, Guid sentBy, DateTimeOffset now)
    {
        ReviewerId = submission.ReviewerId;
        Note = string.IsNullOrWhiteSpace(submission.Note) ? null : submission.Note.Trim();
        DraftFileId = submission.DraftFileId;
        DraftFileName = submission.DraftFileName;
        Status = ReviewStatus.InReview;
        SentAt = now;
        SentBy = sentBy;
        Comments = null;
        DecidedAt = null;
    }
}
