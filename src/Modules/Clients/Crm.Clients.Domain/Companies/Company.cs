namespace Crm.Clients.Domain.Companies;

public enum CompanyRelationship
{
    /// <summary>Owns facilities we audit.</summary>
    Factory = 1,

    /// <summary>A brand that pays for audits of its suppliers.</summary>
    Brand = 2,
}

public enum CompanyStatus
{
    Active = 1,
    Inactive = 2,
}

public enum DataRegion
{
    India = 1,
    EuropeanUnion = 2,
}

public enum RiskLevel
{
    /// <summary>No client research has been done yet.</summary>
    Pending = 0,
    Low = 1,
    Medium = 2,
    High = 3,
}

public sealed record CompanyDetails(
    string LegalName,
    string TradeName,
    CompanyRelationship Relationship,
    string Country,
    string? State,
    string? City,
    string? TaxId,
    string? Website,
    Guid? OwnerId,
    CompanyStatus Status,
    DataRegion DataRegion,
    bool EuTransferAllowed);

/// <summary>A legal entity: a factory owner, or a brand that pays for audits.</summary>
public sealed class Company
{
    public const int NameMaxLength = 200;
    public const int TaxIdMaxLength = 30;
    public const string India = "India";

    private readonly List<Contact> _contacts = [];
    private readonly List<KycDocument> _kycDocuments = [];

    private Company()
    {
    }

    public Guid Id { get; private set; }

    public string LegalName { get; private set; } = string.Empty;

    public string TradeName { get; private set; } = string.Empty;

    public CompanyRelationship Relationship { get; private set; }

    public string Country { get; private set; } = string.Empty;

    /// <summary>Only for India, where it decides between CGST and SGST, or IGST.</summary>
    public string? State { get; private set; }

    public string? City { get; private set; }

    /// <summary>GSTIN in India, the local tax ID elsewhere. Unique when present.</summary>
    public string? TaxId { get; private set; }

    public string? Website { get; private set; }

    public Guid? OwnerId { get; private set; }

    public CompanyStatus Status { get; private set; }

    public DataRegion DataRegion { get; private set; }

    /// <summary>Whether the agreement allows personal data to leave the EU.</summary>
    public bool EuTransferAllowed { get; private set; }

    public RiskLevel Risk { get; private set; }

    public DateOnly ClientSince { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<Contact> Contacts => _contacts;

    public IReadOnlyList<KycDocument> KycDocuments => _kycDocuments;

    public static Company Create(CompanyDetails details, DateOnly today, DateTimeOffset now)
    {
        var company = new Company { Id = Guid.CreateVersion7(now), Risk = RiskLevel.Pending, ClientSince = today, CreatedAt = now };
        company.Update(details, now);
        return company;
    }

    public void Update(CompanyDetails details, DateTimeOffset now)
    {
        LegalName = details.LegalName.Trim();
        TradeName = string.IsNullOrWhiteSpace(details.TradeName) ? LegalName : details.TradeName.Trim();
        Relationship = details.Relationship;
        Country = details.Country.Trim();
        State = Country == India ? Clean(details.State) : null;
        City = Clean(details.City);
        TaxId = Clean(details.TaxId)?.ToUpperInvariant();
        Website = Clean(details.Website);
        OwnerId = details.OwnerId;
        Status = details.Status;
        DataRegion = details.DataRegion;
        EuTransferAllowed = details.DataRegion == DataRegion.EuropeanUnion && details.EuTransferAllowed;
        UpdatedAt = now;
    }

    /// <summary>The rating from the latest client research.</summary>
    public void RecordRisk(RiskLevel risk, DateTimeOffset now)
    {
        Risk = risk;
        UpdatedAt = now;
    }

    public void MarkInactive(DateTimeOffset now)
    {
        Status = CompanyStatus.Inactive;
        UpdatedAt = now;
    }

    public Contact AddContact(ContactDetails details, Guid recordedBy, DateTimeOffset now)
    {
        var contact = new Contact(Id, details, recordedBy, now);
        _contacts.Add(contact);
        return contact;
    }

    public bool RemoveContact(Guid contactId) => _contacts.RemoveAll(c => c.Id == contactId) > 0;

    public KycDocument AddKycDocument(KycDocumentDetails details, KycFile file, Guid uploadedBy, DateTimeOffset now)
    {
        var document = new KycDocument(Id, details, file, uploadedBy, now);
        _kycDocuments.Add(document);
        return document;
    }

    public bool RemoveKycDocument(Guid documentId) => _kycDocuments.RemoveAll(d => d.Id == documentId) > 0;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record ContactDetails(string FullName, string? Role, string Phone, string? Email);

/// <summary>A person at a client company. Their details are personal data.</summary>
public sealed class Contact
{
    private Contact()
    {
    }

    internal Contact(Guid companyId, ContactDetails details, Guid recordedBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        CompanyId = companyId;
        ConsentAt = now;
        ConsentRecordedBy = recordedBy;
        Update(details);
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string? Role { get; private set; }

    public string Phone { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public DateTimeOffset ConsentAt { get; private set; }

    public Guid ConsentRecordedBy { get; private set; }

    public void Update(ContactDetails details)
    {
        FullName = details.FullName.Trim();
        Role = string.IsNullOrWhiteSpace(details.Role) ? null : details.Role.Trim();
        Phone = details.Phone.Trim();
        Email = string.IsNullOrWhiteSpace(details.Email) ? null : details.Email.Trim();
    }
}

/// <param name="ProtectedNumber">The document number, already encrypted.</param>
/// <param name="NumberTail">Its last four characters, kept in the clear for the masked display.</param>
public sealed record KycDocumentDetails(string Type, string ProtectedNumber, string NumberTail, int NumberLength, DateOnly? IssuedOn, DateOnly? ExpiresOn);

public sealed record KycFile(Guid FileId, string FileName);

public enum KycStatus
{
    Pending = 1,
    Verified = 2,
    Expiring = 3,
    Overdue = 4,
}

/// <summary>A know-your-customer document of a company. Checked by Operations before it counts.</summary>
public sealed class KycDocument
{
    /// <summary>A document is shown as expiring this many days before its expiry date.</summary>
    public const int ExpiryWarningDays = 30;

    private KycDocument()
    {
    }

    internal KycDocument(Guid companyId, KycDocumentDetails details, KycFile file, Guid uploadedBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        CompanyId = companyId;
        UploadedBy = uploadedBy;
        UploadedAt = now;
        Apply(details);
        FileId = file.FileId;
        FileName = file.FileName;
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public string ProtectedNumber { get; private set; } = string.Empty;

    public string NumberTail { get; private set; } = string.Empty;

    public int NumberLength { get; private set; }

    public DateOnly? IssuedOn { get; private set; }

    public DateOnly? ExpiresOn { get; private set; }

    public Guid FileId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public Guid? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    /// <summary>Changes the document. It must be verified again, because what was checked is no longer what is stored.</summary>
    public void Replace(KycDocumentDetails details, KycFile? file)
    {
        Apply(details);
        if (file is not null)
        {
            FileId = file.FileId;
            FileName = file.FileName;
        }

        VerifiedBy = null;
        VerifiedAt = null;
    }

    public void Verify(Guid verifiedBy, DateTimeOffset now)
    {
        VerifiedBy = verifiedBy;
        VerifiedAt = now;
    }

    public KycStatus StatusOn(DateOnly today)
    {
        if (ExpiresOn is { } expires && expires < today)
        {
            return KycStatus.Overdue;
        }

        if (VerifiedAt is null)
        {
            return KycStatus.Pending;
        }

        return IsExpiringOn(today) ? KycStatus.Expiring : KycStatus.Verified;
    }

    /// <summary>True from thirty days before the expiry date, and after it.</summary>
    public bool IsExpiringOn(DateOnly today) => ExpiresOn is { } expires && expires <= today.AddDays(ExpiryWarningDays);

    private void Apply(KycDocumentDetails details)
    {
        Type = details.Type.Trim();
        ProtectedNumber = details.ProtectedNumber;
        NumberTail = details.NumberTail;
        NumberLength = details.NumberLength;
        IssuedOn = details.IssuedOn;
        ExpiresOn = details.ExpiresOn;
    }
}
