namespace Crm.Scheduling.Domain;

/// <summary>How the client gets the report (SRS FR-REV-05).</summary>
public enum ReleaseMethod
{
    /// <summary>A private link to the stored copy.</summary>
    SecureLink,

    /// <summary>The client is told that the report is on the portal.</summary>
    PortalNotice,
}

public sealed record StoredReport(Guid FileId, string FileName);

/// <summary>When one stage on the portal was reached. Its name is kept as it was, because a scheme can change.</summary>
public sealed class PortalStep
{
    public const int NameMaxLength = 100;

    private PortalStep()
    {
    }

    internal PortalStep(Guid auditId, int stage, string name, DateOnly reachedOn, Guid recordedBy, DateTimeOffset now)
    {
        AuditId = auditId;
        Stage = stage;
        Name = name;
        ReachedOn = reachedOn;
        RecordedBy = recordedBy;
        RecordedAt = now;
    }

    public Guid AuditId { get; private set; }

    /// <summary>Its place in the stages of the scheme, from 0.</summary>
    public int Stage { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateOnly ReachedOn { get; private set; }

    public Guid RecordedBy { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }
}

/// <summary>
/// Where the record of an audit is on the portal of its scheme, and how far it has come there
/// (SRS FR-PRT-02 to 04, FR-REV-05 and 06). Everything is entered by hand.
/// </summary>
public sealed class PortalRecord
{
    public const int ReferenceMaxLength = 100;
    public const int LinkMaxLength = 500;
    public const int FileNameMaxLength = 255;
    public const int TokenHashLength = 64;
    public const int ReportLinkValidDays = 14;

    private readonly List<PortalStep> _steps = [];

    private PortalRecord()
    {
    }

    /// <summary>The first stage of the scheme is reached when the reference is known.</summary>
    public PortalRecord(Guid auditId, string reference, string link, IReadOnlyList<string> stages, DateOnly today, Guid savedBy, DateTimeOffset now)
    {
        AuditId = auditId;
        CreatedAt = now;
        Stages = [.. stages];
        ChangeReference(reference, link, today, savedBy, now);
        if (stages.Count > 0)
        {
            _steps.Add(new PortalStep(auditId, 0, stages[0], today, savedBy, now));
        }
    }

    public Guid AuditId { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public string Link { get; private set; } = string.Empty;

    /// <summary>The stages of the scheme as they were when the reference was added. A later change of the scheme does not move this audit.</summary>
    public List<string> Stages { get; private set; } = [];

    /// <summary>The place of the stage reached in <see cref="Stages"/>, from 0.</summary>
    public int Stage { get; private set; }

    public DateOnly? SubmittedOn { get; private set; }

    public DateOnly? PublishedOn { get; private set; }

    /// <summary>The day the record last moved on the portal. An audit is late when this is too long ago.</summary>
    public DateOnly LastUpdateOn { get; private set; }

    public ReleaseMethod? ReleasedThrough { get; private set; }

    public DateTimeOffset? ReleasedAt { get; private set; }

    public Guid? ReportFileId { get; private set; }

    public string? ReportFileName { get; private set; }

    /// <summary>SHA-256 of the secret in the client's link. The secret itself is never stored.</summary>
    public string? ReportLinkHash { get; private set; }

    public DateTimeOffset? ReportLinkExpiresAt { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Goes up with each change, so that two people who save at the same moment do not undo each other's work.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Marks the record as changed. Findings and the closing of the audit do this, so that a finding
    /// cannot be added or opened again at the moment the audit is closed.
    /// </summary>
    public void Mark() => Version++;

    public IReadOnlyList<PortalStep> Steps => _steps;

    public void ChangeReference(string reference, string link, DateOnly today, Guid savedBy, DateTimeOffset now)
    {
        Reference = reference.Trim();
        Link = link.Trim();
        LastUpdateOn = today;
        Touch(savedBy, now);
    }

    /// <summary>Moves on to a later stage. Stages in between count as reached on the same day.</summary>
    public bool MoveTo(int stage, IReadOnlyList<string> stages, DateOnly reachedOn, Guid savedBy, DateTimeOffset now)
    {
        if (stage <= Stage || stage >= stages.Count)
        {
            return false;
        }

        Reach(stage, stages, reachedOn, savedBy, now);
        LastUpdateOn = reachedOn;
        Touch(savedBy, now);
        return true;
    }

    /// <summary>The auditor's work is submitted, so what is left is the last stage: the published report.</summary>
    public bool Submit(DateOnly submittedOn, IReadOnlyList<string> stages, DateOnly today, Guid savedBy, DateTimeOffset now)
    {
        if (SubmittedOn is not null)
        {
            return false;
        }

        SubmittedOn = submittedOn;
        Reach(stages.Count - 2, stages, submittedOn, savedBy, now);
        LastUpdateOn = today;
        Touch(savedBy, now);
        return true;
    }

    /// <param name="report">The stored copy. Only for a secure link, where the terms of the scheme allow it.</param>
    public bool Release(
        ReleaseMethod method, DateOnly publishedOn, StoredReport? report, IReadOnlyList<string> stages, DateOnly today, Guid savedBy, DateTimeOffset now)
    {
        if (SubmittedOn is null || ReleasedAt is not null || (method == ReleaseMethod.SecureLink) != (report is not null))
        {
            return false;
        }

        ReleasedThrough = method;
        ReleasedAt = now;
        PublishedOn = publishedOn;
        ReportFileId = report?.FileId;
        ReportFileName = report?.FileName;
        Reach(stages.Count - 1, stages, publishedOn, savedBy, now);
        LastUpdateOn = today;
        Touch(savedBy, now);
        return true;
    }

    /// <summary>Makes the client's link to the stored report. Any earlier link stops working.</summary>
    public bool IssueReportLink(string tokenHash, Guid savedBy, DateTimeOffset now)
    {
        if (ReleasedAt is null || ReportFileId is null)
        {
            return false;
        }

        ReportLinkHash = tokenHash;
        ReportLinkExpiresAt = now.AddDays(ReportLinkValidDays);
        Touch(savedBy, now);
        return true;
    }

    /// <summary>A web address, without a user name or password in it. Portal passwords are never kept.</summary>
    public static bool IsLink(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.UserInfo.Length == 0;

    private void Reach(int stage, IReadOnlyList<string> stages, DateOnly reachedOn, Guid savedBy, DateTimeOffset now)
    {
        for (var next = Stage + 1; next <= stage; next++)
        {
            _steps.Add(new PortalStep(AuditId, next, stages[next], reachedOn, savedBy, now));
            Stage = next;
        }
    }

    private void Touch(Guid savedBy, DateTimeOffset now)
    {
        UpdatedBy = savedBy;
        UpdatedAt = now;
        Version++;
    }
}
