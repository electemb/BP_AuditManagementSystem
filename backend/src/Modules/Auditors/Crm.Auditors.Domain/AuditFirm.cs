namespace Crm.Auditors.Domain;

public enum FirmStatus
{
    Active = 1,
    Ended = 2,
}

/// <summary>A file kept in the file store, with the name it was uploaded under.</summary>
public sealed record StoredDocument(Guid FileId, string FileName);

public sealed record AuditFirmDetails(
    string Name,
    string City,
    string TaxId,
    string ContactName,
    string Phone,
    string Email,
    FirmStatus Status,
    DateOnly ContractFrom,
    DateOnly ContractTo);

/// <summary>A firm that supplies external auditors under a contract.</summary>
public sealed class AuditFirm
{
    public const int NameMaxLength = 200;
    public const int ShortTextMaxLength = 100;
    public const int TaxIdMaxLength = 30;

    private AuditFirm()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    /// <summary>GSTIN in India, the local tax ID elsewhere.</summary>
    public string TaxId { get; private set; } = string.Empty;

    public string ContactName { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public FirmStatus Status { get; private set; }

    public DateOnly ContractFrom { get; private set; }

    public DateOnly ContractTo { get; private set; }

    public Guid? ContractFileId { get; private set; }

    public string? ContractFileName { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <returns>Null when the contract would end before it starts.</returns>
    public static AuditFirm? Create(AuditFirmDetails details, StoredDocument? contract, DateTimeOffset now)
    {
        var firm = new AuditFirm { Id = Guid.CreateVersion7(now), CreatedAt = now };
        return firm.Update(details, contract) ? firm : null;
    }

    /// <param name="contract">A newly uploaded signed contract, or null to keep the one on file.</param>
    /// <returns>False when the contract would end before it starts.</returns>
    public bool Update(AuditFirmDetails details, StoredDocument? contract)
    {
        if (details.ContractTo < details.ContractFrom)
        {
            return false;
        }

        Name = details.Name.Trim();
        City = details.City.Trim();
        TaxId = details.TaxId.Trim().ToUpperInvariant();
        ContactName = details.ContactName.Trim();
        Phone = details.Phone.Trim();
        Email = details.Email.Trim().ToLowerInvariant();
        Status = details.Status;
        ContractFrom = details.ContractFrom;
        ContractTo = details.ContractTo;
        if (contract is not null)
        {
            ContractFileId = contract.FileId;
            ContractFileName = contract.FileName;
        }

        return true;
    }
}
