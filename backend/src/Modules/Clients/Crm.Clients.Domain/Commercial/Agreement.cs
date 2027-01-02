using Crm.Clients.Domain.Enrollments;

namespace Crm.Clients.Domain.Commercial;

public enum AgreementStatus
{
    AwaitingClient = 0,
    Signed = 1,

    /// <summary>The quotation was revised or rejected before the client signed.</summary>
    Withdrawn = 2,
}

public enum SigningMethod
{
    /// <summary>The client signs through a link, with no account.</summary>
    ESignature = 0,

    /// <summary>The client signed on paper and the signed copy is uploaded.</summary>
    SignedCopy = 1,
}

public enum AgreementLinkState
{
    Open = 0,
    Expired = 1,
    Closed = 2,
}

public sealed record SignedCopy(Guid FileId, string FileName);

/// <summary>
/// The offer agreement made when a client accepts a quotation (SRS FR-QT-04 and 05). Its terms
/// are copied when it is made, so later changes to prices or settings never alter it, and it
/// is locked once signed.
/// </summary>
public sealed class Agreement
{
    public const int NumberMaxLength = 24;
    public const int NameMaxLength = 200;
    public const int LinkValidDays = 30;

    private Agreement()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For people: AGR-2026-27-009.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid QuotationId { get; private set; }

    public Guid CompanyId { get; private set; }

    public SigningMethod Method { get; private set; }

    /// <summary>Who is expected to sign for the client.</summary>
    public string SignatoryName { get; private set; } = string.Empty;

    public DateOnly AgreementDate { get; private set; }

    /// <summary>The share of the fee to collect before the audit is scheduled.</summary>
    public int AdvancePercent { get; private set; }

    public AgreementStatus Status { get; private set; }

    /// <summary>The parties, scope and fee as they stood when the agreement was made, as JSON.</summary>
    public string Terms { get; private set; } = string.Empty;

    public DateOnly? SignedOn { get; private set; }

    public DateTimeOffset? SignedAt { get; private set; }

    /// <summary>The name the client typed, or the signatory on the signed copy.</summary>
    public string? SignedByName { get; private set; }

    public string? SignedIpAddress { get; private set; }

    public string? SignedUserAgent { get; private set; }

    public Guid? SignedFileId { get; private set; }

    public string? SignedFileName { get; private set; }

    /// <summary>The employee who uploaded the signed copy.</summary>
    public Guid? RecordedBy { get; private set; }

    /// <summary>SHA-256 of the signing link's secret. The secret itself is never stored.</summary>
    public string? LinkTokenHash { get; private set; }

    public DateTimeOffset? LinkExpiresAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static string NumberFor(string financialYear, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"AGR-{financialYear}-{sequence:D3}");

    public static Agreement Create(
        string number, Quotation quotation, SigningMethod method, string signatoryName, DateOnly agreementDate, int advancePercent,
        string terms, Guid by, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            Number = number,
            QuotationId = quotation.Id,
            CompanyId = quotation.CompanyId,
            Method = method,
            SignatoryName = signatoryName.Trim(),
            AgreementDate = agreementDate,
            AdvancePercent = advancePercent,
            Status = AgreementStatus.AwaitingClient,
            Terms = terms,
            CreatedBy = by,
            CreatedAt = now,
            UpdatedAt = now,
        };

    /// <summary>
    /// Replaces the signing link. Any earlier link stops working. The link keeps working after
    /// the client signs, so they can come back and print the agreement until it expires.
    /// </summary>
    public bool IssueLink(string tokenHash, DateTimeOffset now)
    {
        if (Status != AgreementStatus.AwaitingClient)
        {
            return false;
        }

        LinkTokenHash = tokenHash;
        LinkExpiresAt = now.AddDays(LinkValidDays);
        UpdatedAt = now;
        return true;
    }

    public AgreementLinkState LinkStateAt(DateTimeOffset now) => Status switch
    {
        AgreementStatus.Withdrawn => AgreementLinkState.Closed,
        _ when LinkExpiresAt is { } expires && expires <= now => AgreementLinkState.Expired,
        _ => AgreementLinkState.Open,
    };

    /// <summary>The client typed their name on the signing link and confirmed their authority.</summary>
    public bool SignByClient(string fullName, ConsentOrigin origin, DateOnly today, DateTimeOffset now)
    {
        if (Status != AgreementStatus.AwaitingClient)
        {
            return false;
        }

        MarkSigned(fullName.Trim(), today, now);
        SignedIpAddress = origin.IpAddress;
        SignedUserAgent = origin.UserAgent is { Length: > 400 } agent ? agent[..400] : origin.UserAgent;
        return true;
    }

    /// <summary>An employee uploaded the copy the client signed on paper.</summary>
    public bool RecordSignedCopy(SignedCopy copy, DateOnly signedOn, Guid by, DateTimeOffset now)
    {
        if (Status != AgreementStatus.AwaitingClient)
        {
            return false;
        }

        MarkSigned(SignatoryName, signedOn, now);
        SignedFileId = copy.FileId;
        SignedFileName = copy.FileName;
        RecordedBy = by;
        return true;
    }

    public bool Withdraw(DateTimeOffset now)
    {
        if (Status != AgreementStatus.AwaitingClient)
        {
            return false;
        }

        Status = AgreementStatus.Withdrawn;
        UpdatedAt = now;
        return true;
    }

    private void MarkSigned(string name, DateOnly on, DateTimeOffset now)
    {
        Status = AgreementStatus.Signed;
        SignedByName = name;
        SignedOn = on;
        SignedAt = now;
        UpdatedAt = now;
    }
}
