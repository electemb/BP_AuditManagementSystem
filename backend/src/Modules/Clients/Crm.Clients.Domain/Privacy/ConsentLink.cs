namespace Crm.Clients.Domain.Privacy;

/// <summary>
/// A link that lets one person see and withdraw their consents, and ask about their data, with no account (SRS NFR-PII-03).
/// Only a hash of the link's secret is stored.
/// </summary>
public sealed class ConsentLink
{
    public const int LifetimeInDays = 30;

    private ConsentLink()
    {
    }

    public ConsentLink(string tokenHash, Guid companyId, string subjectName, Guid createdBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        TokenHash = tokenHash;
        CompanyId = companyId;
        SubjectName = subjectName;
        CreatedBy = createdBy;
        CreatedAt = now;
        ExpiresAt = now.AddDays(LifetimeInDays);
    }

    public Guid Id { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public Guid CompanyId { get; private set; }

    public string SubjectName { get; private set; } = string.Empty;

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }
}
