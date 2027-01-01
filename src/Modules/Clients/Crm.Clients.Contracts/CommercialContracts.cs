namespace Crm.Clients.Contracts;

// ---------- Business details and rate cards ----------

/// <summary>The organisation's details printed on documents, and the commercial rules applied to quotations.</summary>
/// <param name="AppName">What the application is called in the menu, on the sign-in page and in the browser tab.</param>
public sealed record BusinessProfileRequest(
    string AppName,
    string TradingName,
    string LegalName,
    string Gstin,
    string Pan,
    string State,
    string Phone,
    string Email,
    string Address,
    int AdvancePercent,
    decimal DiscountLimitPercent,
    decimal GstRatePercent,
    string SacCode,
    string LutNumber);

/// <param name="UpdatedAt">Empty until an Admin has saved the details once.</param>
/// <param name="LogoFileName">Null while the built-in logo is in use.</param>
public sealed record BusinessProfileResponse(
    string AppName,
    string? LogoFileName,
    string TradingName,
    string LegalName,
    string Gstin,
    string Pan,
    string State,
    string Phone,
    string Email,
    string Address,
    int AdvancePercent,
    decimal DiscountLimitPercent,
    decimal GstRatePercent,
    string SacCode,
    string LutNumber,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<string> States);

/// <summary>What anyone may know before signing in: the name and logo the application goes by.</summary>
/// <param name="LogoId">Changes when the logo does, so a browser fetches the new one. Null while the built-in logo is in use.</param>
public sealed record BrandingResponse(string AppName, string OrganisationName, Guid? LogoId);

public sealed record SizeBandRequest(int WorkersUpTo, int ManDays);

/// <param name="Region">India or International.</param>
public sealed record RateCardRequest(
    string SchemeCode,
    string Region,
    decimal DayRate,
    decimal ReportFee,
    decimal LodgingPerNight,
    decimal? PortalFee,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    IReadOnlyList<SizeBandRequest> Bands);

public sealed record RateCardResponse(
    Guid Id,
    string SchemeCode,
    string SchemeName,
    string Region,
    string Currency,
    decimal DayRate,
    decimal ReportFee,
    decimal LodgingPerNight,
    decimal PortalFee,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    IReadOnlyList<SizeBandRequest> Bands);

// ---------- Quotations ----------

public sealed record FeeLineRequest(string Item, decimal Quantity, decimal Rate);

/// <param name="EnrollmentId">Used when the quotation is created. Ignored afterwards.</param>
/// <param name="Note">A note for the client, or what changed when this is a revision.</param>
public sealed record QuotationRequest(
    Guid EnrollmentId,
    DateOnly? QuotedOn,
    DateOnly? ValidUntil,
    IReadOnlyList<FeeLineRequest> Lines,
    decimal DiscountPercent,
    string? DiscountReason,
    string? Note);

/// <param name="Channel">Email or WhatsApp.</param>
public sealed record SendQuotationRequest(IReadOnlyList<Guid> ContactIds, string Channel, string? Message);

/// <summary>An approved enrollment a quotation can be made for, with the fees its rate card gives.</summary>
/// <param name="Conditions">The conditions the research decision set, if any.</param>
/// <param name="HasRateCard">False when no rate card covers this scheme and region today.</param>
public sealed record QuotableEnrollment(
    Guid EnrollmentId,
    string Number,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string Currency,
    string? Conditions,
    bool HasRateCard,
    IReadOnlyList<FeeLineRequest> Fees,
    QuotationTax Tax);

/// <param name="Treatment">Export, IntraState or InterState.</param>
public sealed record QuotationTax(string Treatment, decimal RatePercent);

public sealed record QuotationOptionsResponse(
    IReadOnlyList<QuotableEnrollment> Enrollments,
    decimal DiscountLimitPercent,
    decimal MaxDiscountPercent,
    DateOnly Today,
    int DefaultValidDays);

/// <param name="Status">Draft, Sent, Negotiation, Accepted, Rejected or Expired.</param>
public sealed record QuotationListItem(
    Guid Id,
    string Number,
    int Revision,
    Guid EnrollmentId,
    Guid CompanyId,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string Currency,
    DateOnly QuotedOn,
    DateOnly ValidUntil,
    decimal DiscountPercent,
    decimal Total,
    string Status,
    Guid? OwnerId,
    string? OwnerName,
    bool NeedsDiscountApproval);

public sealed record QuotationLineResponse(string Item, decimal Quantity, decimal Rate, decimal Amount);

public sealed record QuotationAmounts(
    decimal Subtotal,
    decimal DiscountAmount,
    decimal Net,
    QuotationTax Tax,
    decimal TaxAmount,
    decimal Total);

public sealed record QuotationRevisionResponse(int Revision, DateTimeOffset MadeAt, string? MadeBy, string? Note, decimal NetAmount);

public sealed record OrganisationBlock(string Name, string Address, string Gstin, string Pan, string Email, string Phone);

/// <param name="TaxLabel">GSTIN for an Indian company, Tax ID otherwise.</param>
public sealed record BillToBlock(string Name, string? Address, string Region, string TaxLabel, string? TaxId);

/// <param name="SupplyLine">Export of services, or the place of supply.</param>
public sealed record AuditBlock(string SchemeName, string PortalName, string FacilityName, string Place, string SupplyLine);

/// <summary>Who and what a quotation or agreement is printed for.</summary>
public sealed record DocumentParties(OrganisationBlock Organisation, BillToBlock BillTo, AuditBlock Audit, string SacCode);

/// <summary>Someone at the client the quotation can be sent to. No contact details, only whether an email is on file.</summary>
public sealed record QuotationContact(Guid Id, string Name, string? Role, bool HasEmail);

public sealed record QuotationAgreementLink(Guid Id, string Number, string Status);

public sealed record QuotationRights(
    bool Edit, bool Delete, bool Send, bool ApproveDiscount, bool Reject, bool Revise, bool Accept);

/// <param name="DiscountApproval">NotNeeded, Needed or Approved.</param>
/// <param name="Note">The note on the current revision.</param>
/// <param name="AdvancePercent">The advance the terms quote, and the one offered when the client accepts.</param>
public sealed record QuotationResponse(
    QuotationListItem Summary,
    string EnrollmentNumber,
    string CompanyLegalName,
    IReadOnlyList<QuotationLineResponse> Lines,
    QuotationAmounts Amounts,
    string? DiscountReason,
    string DiscountApproval,
    decimal DiscountLimitPercent,
    string? Note,
    IReadOnlyList<QuotationRevisionResponse> Revisions,
    DocumentParties Document,
    int AdvancePercent,
    string? Conditions,
    string? RejectedReason,
    DateTimeOffset? SentAt,
    string? SentChannel,
    string? SentTo,
    QuotationAgreementLink? Agreement,
    IReadOnlyList<QuotationContact> Contacts,
    QuotationRights Can);

// ---------- Agreements ----------

/// <param name="Status">AwaitingClient, Signed or Withdrawn.</param>
/// <param name="Value">The total of the quotation, with tax.</param>
public sealed record AgreementListItem(
    Guid Id,
    string Number,
    Guid QuotationId,
    string QuotationNumber,
    Guid CompanyId,
    string CompanyName,
    string FacilityName,
    string SchemeName,
    string Currency,
    decimal Value,
    DateOnly? SignedOn,
    string Status);

/// <summary>The agreement's wording is filled from these, copied when the agreement is made.</summary>
/// <param name="TemplateVersion">Which wording of the agreement these terms belong to.</param>
public sealed record AgreementTerms(
    string TemplateVersion,
    DocumentParties Parties,
    string QuotationNumber,
    string ClientLegalName,
    string OwnerName,
    decimal ManDays,
    string Currency,
    decimal NetAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    string DataRegion,
    string PrivacyNoticeVersion);

/// <param name="Method">ESignature or SignedCopy.</param>
/// <param name="ClientLinkToken">The secret of the signing link. Returned only when the link is made.</param>
/// <param name="Proforma">The proforma raised when the agreement was signed, for those who may see billing.</param>
/// <param name="CanCreateProforma">True when a signed agreement has no proforma and the user may raise one.</param>
public sealed record AgreementResponse(
    AgreementListItem Summary,
    AgreementTerms Terms,
    string Method,
    string SignatoryName,
    DateOnly AgreementDate,
    int AdvancePercent,
    string? SignedByName,
    string? SignedFileName,
    Guid EnrollmentId,
    string EnrollmentNumber,
    DateTimeOffset? LinkExpiresAt,
    bool CanSign,
    string? ClientLinkToken,
    AgreementProformaLink? Proforma = null,
    bool CanCreateProforma = false);

/// <summary>What the client sees on the signing link.</summary>
public sealed record ClientAgreementResponse(
    string Number,
    string Status,
    AgreementTerms Terms,
    DateOnly AgreementDate,
    DateOnly? SignedOn,
    string? SignedByName);

public sealed record ClientSignatureRequest(string FullName, bool HasAuthority);
