namespace Crm.Clients.Contracts;

/// <summary>A KYC document that has expired or soon will.</summary>
public sealed record ExpiringKycLine(Guid Id, Guid CompanyId, string CompanyName, string Type, DateOnly ExpiresOn);

/// <param name="Relationship">Factory or Brand.</param>
/// <param name="Status">Active or Inactive.</param>
/// <param name="DataRegion">India or EuropeanUnion.</param>
public sealed record CompanyRequest(
    string LegalName,
    string? TradeName,
    string Relationship,
    string Country,
    string? State,
    string? City,
    string? TaxId,
    string? Website,
    Guid? OwnerId,
    string Status,
    string DataRegion,
    bool EuTransferAllowed);

/// <param name="KycExpiring">A KYC document expires within thirty days or has expired.</param>
public sealed record CompanyListItem(
    Guid Id,
    string LegalName,
    string TradeName,
    string Relationship,
    string? TaxId,
    string Country,
    string? State,
    string? City,
    string? Website,
    bool EuTransferAllowed,
    int FacilityCount,
    string Risk,
    string Status,
    Guid? OwnerId,
    string? OwnerName,
    string DataRegion,
    DateOnly ClientSince,
    bool KycExpiring);

/// <param name="CanUnmask">Whether the caller may reveal contact details and KYC numbers, and open KYC files.</param>
public sealed record CompanyResponse(
    Guid Id,
    string LegalName,
    string TradeName,
    string Relationship,
    string? TaxId,
    string Country,
    string? State,
    string? City,
    string? Website,
    string Risk,
    string Status,
    Guid? OwnerId,
    string? OwnerName,
    string DataRegion,
    bool EuTransferAllowed,
    DateOnly ClientSince,
    bool CanUnmask,
    bool CanOpenKyc,
    IReadOnlyList<ContactResponse> Contacts,
    IReadOnlyList<KycDocumentResponse> KycDocuments,
    IReadOnlyList<FacilityResponse> Facilities,
    IReadOnlyList<ConsentResponse> Consents);

/// <param name="Phone">Send the masked value back unchanged to keep the stored number.</param>
public sealed record ContactRequest(string FullName, string? Role, string Phone, string? Email, bool Consent);

public sealed record ContactResponse(Guid Id, string FullName, string? Role, string Phone, string Email);

/// <param name="Number">Masked: only the last four characters show.</param>
/// <param name="Status">Pending, Verified, Expiring or Overdue.</param>
public sealed record KycDocumentResponse(
    Guid Id,
    string Type,
    string FileName,
    string Number,
    DateOnly? IssuedOn,
    DateOnly? ExpiresOn,
    string? VerifiedByName,
    DateTimeOffset? VerifiedAt,
    string Status);
