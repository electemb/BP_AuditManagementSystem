namespace Crm.Clients.Domain.Enrollments;

public enum EnrollmentLinkState
{
    Open = 0,
    Used = 1,
    Expired = 2,
}

/// <summary>
/// A link that lets a client with no account fill in the enrollment form once (SRS FR-ENR-01).
/// Only a hash of the link's secret is stored.
/// </summary>
public sealed class EnrollmentLink
{
    public static readonly IReadOnlyList<int> AllowedLifetimesInDays = [3, 7, 14];

    private EnrollmentLink()
    {
    }

    public EnrollmentLink(
        string tokenHash, string contactName, string email, string schemeCode, int lifetimeInDays, Guid createdBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        TokenHash = tokenHash;
        ContactName = contactName.Trim();
        Email = email.Trim();
        SchemeCode = schemeCode.Trim().ToUpperInvariant();
        CreatedBy = createdBy;
        CreatedAt = now;
        ExpiresAt = now.AddDays(lifetimeInDays);
    }

    public Guid Id { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public string ContactName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string SchemeCode { get; private set; } = string.Empty;

    /// <summary>Owns the enrollment that comes back.</summary>
    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public Guid? EnrollmentId { get; private set; }

    public EnrollmentLinkState StateAt(DateTimeOffset now) =>
        UsedAt is not null ? EnrollmentLinkState.Used : now >= ExpiresAt ? EnrollmentLinkState.Expired : EnrollmentLinkState.Open;

    public void MarkUsed(Guid enrollmentId, DateTimeOffset now)
    {
        UsedAt = now;
        EnrollmentId = enrollmentId;
    }
}
