namespace Crm.Clients.Contracts;

/// <param name="Channel">Signed form, Client link or Email.</param>
/// <param name="AuditServices">Required: contact details and KYC may be used to carry out the audit.</param>
public sealed record ConsentInput(string GivenBy, string Channel, bool AuditServices, bool ShareReportWithBrand, bool Marketing);

/// <param name="FileKey">The name of the multipart part that holds this document's file. A row with no file is not saved.</param>
public sealed record ApplicationDocument(string? Type, string? Number, DateOnly? ExpiresOn, string? FileKey);

/// <summary>
/// One enrollment application: the client, the facility, the people, their consent, the KYC
/// documents and the scheme. Everything is saved together or not at all.
/// </summary>
/// <param name="LeadId">The lead being converted, if any. It becomes Converted.</param>
/// <param name="CompanyId">An existing client. Leave empty and fill <paramref name="Company"/> for a new one.</param>
/// <param name="Company">A new client. Relationship, status, data region and owner are set by the server.</param>
/// <param name="FacilityId">A facility already on record. Leave empty and fill <paramref name="Facility"/> for a new one.</param>
/// <param name="Contacts">Phone and email of a lead's contact may be sent back masked; the stored values are then used.</param>
/// <param name="PayingCompanyId">A brand that pays. Empty when the client pays.</param>
/// <param name="SaveAsDraft">Keep it as a draft instead of submitting it to Operations.</param>
public sealed record EnrollmentApplicationRequest(
    Guid? LeadId,
    Guid? CompanyId,
    CompanyRequest? Company,
    Guid? FacilityId,
    FacilityRequest? Facility,
    ConsentInput? Consent,
    IReadOnlyList<ContactRequest>? Contacts,
    Guid? PayingCompanyId,
    IReadOnlyList<ApplicationDocument>? Documents,
    string? SchemeCode,
    DateOnly? PreferredFrom,
    DateOnly? PreferredTo,
    DateOnly? LastAuditOn,
    string? ScopeNotes,
    bool SaveAsDraft = false);

/// <param name="Source">Lead, ExistingClient or ClientLink.</param>
public sealed record EnrollmentUpdateRequest(
    Guid FacilityId, string SchemeCode, Guid PayingCompanyId, Guid? OwnerId, string Source, string? ScopeNotes);

/// <param name="Status">Draft, Submitted, UnderResearch, OnHold, Approved or Rejected.</param>
/// <param name="IsLocked">Research has started, so the facility, scheme and paying party are fixed.</param>
public sealed record EnrollmentListItem(
    Guid Id,
    string Number,
    Guid CompanyId,
    string CompanyName,
    Guid FacilityId,
    string FacilityName,
    string SchemeCode,
    string SchemeName,
    Guid PayingCompanyId,
    string Source,
    DateOnly? SubmittedOn,
    Guid? OwnerId,
    string? OwnerName,
    string Status,
    string? ScopeNotes,
    bool IsLocked,
    bool CanBePutOnHold);

/// <param name="Purpose">AuditServices, ShareReportWithBrand or Marketing.</param>
public sealed record ConsentResponse(
    Guid Id, string Purpose, string SubjectName, string Channel, string NoticeVersion, DateTimeOffset GrantedAt);

public sealed record EnrollmentResponse(
    EnrollmentListItem Summary,
    string CompanyLegalName,
    string PayingCompanyName,
    string? HoldReason,
    string? StatusBeforeHold,
    int Workers,
    IReadOnlyList<string> Processes,
    string PortalIdLabel,
    string? PortalIdValue,
    DateOnly? PreferredFrom,
    DateOnly? PreferredTo,
    DateOnly? LastAuditOn,
    string? BuyerName,
    DateOnly? ReportNeededBy,
    bool CanOpenKyc,
    IReadOnlyList<KycDocumentResponse> KycDocuments,
    IReadOnlyList<ConsentResponse> Consents,
    EnrollmentResearch? Research,
    EnrollmentQuotation? Quotation);

/// <param name="ExpiresInDays">3, 7 or 14.</param>
public sealed record CreateEnrollmentLinkRequest(string ContactName, string Email, string SchemeCode, int ExpiresInDays);

/// <param name="Token">Shown once. Only its hash is stored, so it cannot be read again.</param>
public sealed record EnrollmentLinkResponse(Guid Id, string Token, string ContactName, DateTimeOffset ExpiresAt);

/// <summary>What the client's form needs: who it was sent to and the choices it offers.</summary>
public sealed record ClientEnrollmentFormResponse(
    string ContactName,
    string Email,
    string SchemeCode,
    IReadOnlyList<SchemeOption> Schemes,
    IReadOnlyList<string> Countries,
    IReadOnlyList<string> IndianStates,
    IReadOnlyList<string> KycDocumentTypes,
    IReadOnlyList<string> FacilityTypes,
    IReadOnlyList<string> Processes,
    string PrivacyNoticeVersion);

/// <summary>What a client sends from the link. They have no account, so nothing here is trusted beyond the link itself.</summary>
public sealed record ClientApplicationRequest(
    bool ConsentAuditServices,
    bool ConsentShareReport,
    bool ConsentMarketing,
    string? FullName,
    string? JobTitle,
    string? Phone,
    string? Email,
    string? LegalName,
    string? TradeName,
    string? Country,
    string? State,
    string? TaxId,
    FacilityRequest? Facility,
    IReadOnlyList<ApplicationDocument>? Documents,
    string? SchemeCode,
    string? BuyerName,
    DateOnly? ReportNeededBy,
    string? Notes);

public sealed record ClientApplicationReceipt(string Number);
