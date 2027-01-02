namespace Crm.Clients.Domain.Enrollments;

public enum ConsentPurpose
{
    AuditServices = 0,
    ShareReportWithBrand = 1,
    Marketing = 2,
}

/// <summary>Where the consent was given from. Recorded as evidence (SRS FR-ENR-05).</summary>
public sealed record ConsentOrigin(string? IpAddress, string? UserAgent);

/// <summary>One person's consent for one purpose, with the notice they agreed to. Never edited.</summary>
public sealed class ConsentRecord
{
    public const int NameMaxLength = 200;
    public const int ChannelMaxLength = 50;

    private ConsentRecord()
    {
    }

    public ConsentRecord(
        Guid companyId,
        Guid enrollmentId,
        string subjectName,
        ConsentPurpose purpose,
        string noticeVersion,
        string channel,
        ConsentOrigin origin,
        Guid? recordedBy,
        DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        CompanyId = companyId;
        EnrollmentId = enrollmentId;
        SubjectName = subjectName.Trim();
        Purpose = purpose;
        NoticeVersion = noticeVersion;
        Channel = channel.Trim();
        IpAddress = origin.IpAddress;
        UserAgent = origin.UserAgent is { Length: > 400 } agent ? agent[..400] : origin.UserAgent;
        RecordedBy = recordedBy;
        GrantedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid EnrollmentId { get; private set; }

    public string SubjectName { get; private set; } = string.Empty;

    public ConsentPurpose Purpose { get; private set; }

    public string NoticeVersion { get; private set; } = string.Empty;

    /// <summary>Signed form, Client link or Email.</summary>
    public string Channel { get; private set; } = string.Empty;

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    /// <summary>The member of staff who recorded it. Null when the client ticked the box themselves.</summary>
    public Guid? RecordedBy { get; private set; }

    public DateTimeOffset GrantedAt { get; private set; }
}
