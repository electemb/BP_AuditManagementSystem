namespace Crm.Auditors.Contracts;

public sealed record ReasonRequest(string Reason);

/// <param name="Field">phone, email, pan or account.</param>
public sealed record RevealRequest(string Field, string Reason);

public sealed record RevealResponse(string Value);

/// <param name="Status">Valid, Expiring or Expired.</param>
public sealed record QualificationResponse(
    Guid Id,
    string SchemeCode,
    string SchemeName,
    string RegistrationNumber,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    string? ProofFileName,
    string Status);

public sealed record ConflictResponse(Guid Id, Guid CompanyId, string CompanyName, string Reason, DateOnly DeclaredOn);

/// <param name="Kind">Leave or Available.</param>
/// <param name="Label">The type of leave. Empty for declared availability.</param>
public sealed record AvailabilityResponse(Guid Id, string Kind, string Label, DateOnly From, DateOnly To);

/// <summary>One line of a CV. Which fields are filled depends on the kind.</summary>
/// <param name="Kind">Education, Training, Certification or Experience.</param>
/// <param name="Title">The course, the training, the certification or the designation.</param>
/// <param name="Organisation">The college, who gave the training, who issued the certificate or the employer.</param>
/// <param name="Reference">The grade for education; the certificate number for a certification.</param>
public sealed record CvResponse(
    Guid Id,
    string Kind,
    string Title,
    string Organisation,
    string? Level,
    string? Reference,
    int? Year,
    DateOnly? From,
    DateOnly? To,
    decimal? Hours,
    string? Notes,
    string? FileName);

/// <summary>An audit done before joining the pool.</summary>
public sealed record PastAuditResponse(
    Guid Id,
    string Client,
    string SchemeCode,
    string SchemeName,
    DateOnly AuditedOn,
    int ManDays,
    string Role,
    string? ProofFileName);

/// <param name="Type">Internal or External. Anyone not employed full time is external.</param>
/// <param name="Employment">FullTime, Freelancer or Contract.</param>
/// <param name="ConductAccepted">The code of conduct now in force has been accepted.</param>
/// <param name="Status">Onboarding, Active or Ended.</param>
public sealed record AuditorListItem(
    Guid Id,
    string FullName,
    string Type,
    string Employment,
    Guid? FirmId,
    string? FirmName,
    string BaseCity,
    IReadOnlyList<string> Languages,
    IReadOnlyList<QualificationResponse> Qualifications,
    bool ConductAccepted,
    string Status);

public sealed record AuditorListResponse(IReadOnlyList<AuditorListItem> Items, bool CanCreate, bool CanUpdate);

/// <summary>The steps an external auditor completes before offers can be sent.</summary>
public sealed record OnboardingResponse(bool Kyc, bool Terms, bool Nda, bool Bank);

/// <param name="FeeBasis">PerDay or PerAudit.</param>
/// <param name="Pan">Masked. Null when none is on file, or the reader may not see it.</param>
public sealed record TermsResponse(
    string FeeBasis,
    decimal Rate,
    string Currency,
    DateOnly? RateValidFrom,
    DateOnly? RateValidTo,
    string? Pan,
    bool PanOnFile,
    string? IdFileName);

/// <param name="AccountNumber">Masked.</param>
public sealed record BankResponse(string BankName, string AccountNumber, string Ifsc);

/// <param name="SeeHistory">Audit history is for those who read the schedule.</param>
public sealed record AuditorRights(bool Update, bool RevealContact, bool RevealPan, bool RevealAccount, bool OpenIdDocument, bool SeeHistory);

/// <param name="Phone">Masked.</param>
/// <param name="Email">Masked.</param>
/// <param name="Onboarding">Null for an employee.</param>
/// <param name="Terms">Null when the reader may not see fees.</param>
/// <param name="Bank">Null when the reader may not see bank details, or none are on file.</param>
/// <param name="ConductAcceptedAt">When the code of conduct now in force was accepted. Null while that is pending.</param>
public sealed record AuditorResponse(
    Guid Id,
    string FullName,
    string Type,
    string Employment,
    Guid? FirmId,
    string? FirmName,
    DateOnly? ContractFrom,
    DateOnly? ContractTo,
    DateTimeOffset? ConductAcceptedAt,
    string BaseCity,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Regions,
    string Phone,
    string Email,
    string Status,
    DateOnly JoinedOn,
    DateOnly? EndedOn,
    string? EndReason,
    OnboardingResponse? Onboarding,
    IReadOnlyList<QualificationResponse> Qualifications,
    IReadOnlyList<ConflictResponse> Conflicts,
    IReadOnlyList<AvailabilityResponse> Availability,
    IReadOnlyList<CvResponse> Cv,
    IReadOnlyList<PastAuditResponse> PastAudits,
    TermsResponse? Terms,
    BankResponse? Bank,
    bool MaySeeBank,
    AuditorRights Can);

/// <param name="Id">The qualification being kept or changed. Null for a new one.</param>
/// <param name="FileKey">The name of the multipart file part holding the proof, when one is attached.</param>
public sealed record QualificationLine(
    Guid? Id,
    string? SchemeCode,
    string? RegistrationNumber,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    string? FileKey);

public sealed record ConflictLine(Guid CompanyId, string? Reason);

/// <param name="Id">The entry being kept or changed. Null for a new one.</param>
/// <param name="Kind">Education, Training, Certification or Experience.</param>
/// <param name="FileKey">The name of the multipart file part holding the certificate, when one is attached.</param>
public sealed record CvLine(
    Guid? Id,
    string? Kind,
    string? Title,
    string? Organisation,
    string? Level,
    string? Reference,
    int? Year,
    DateOnly? From,
    DateOnly? To,
    decimal? Hours,
    string? Notes,
    string? FileKey);

public sealed record PastAuditRequest(string? Client, string? SchemeCode, DateOnly? AuditedOn, int? ManDays, string? Role);

/// <summary>Everything on the auditor form. It travels as the JSON part of a multipart request, next to the files.</summary>
/// <param name="Phone">When editing, the masked value sent back unchanged keeps the stored one. The same goes for the email.</param>
/// <param name="Pan">Blank keeps the number on file.</param>
/// <param name="AccountNumber">Blank keeps the number on file.</param>
/// <param name="Employment">FullTime, Freelancer or Contract.</param>
/// <param name="FirmId">Contract only. Empty for a direct contract.</param>
public sealed record AuditorRequest(
    string? FullName,
    string? Employment,
    Guid? FirmId,
    DateOnly? ContractFrom,
    DateOnly? ContractTo,
    string? BaseCity,
    string? Phone,
    string? Email,
    IReadOnlyList<string>? Languages,
    IReadOnlyList<string>? Regions,
    IReadOnlyList<QualificationLine>? Qualifications,
    IReadOnlyList<CvLine>? Cv,
    string? FeeBasis,
    decimal? Rate,
    DateOnly? RateValidFrom,
    DateOnly? RateValidTo,
    string? Pan,
    bool KycVerified,
    bool TermsSigned,
    bool NdaSigned,
    string? BankName,
    string? Ifsc,
    string? AccountNumber,
    IReadOnlyList<ConflictLine>? Conflicts);

/// <param name="Kind">Leave or Available.</param>
/// <summary>What an auditor changes about themselves.</summary>
public sealed record MyContactRequest(string? Phone, string? BaseCity, IReadOnlyList<string>? Languages);

/// <summary>A conflict of interest an auditor declares.</summary>
public sealed record MyConflictRequest(Guid? CompanyId, string? Reason);

public sealed record AvailabilityRequest(string? Kind, string? Label, DateOnly? From, DateOnly? To);

public sealed record SchemeOption(string Code, string Name);

public sealed record FirmOption(Guid Id, string Name, string City);

public sealed record CompanyOption(Guid Id, string Name);

/// <summary>The choices on the auditor forms.</summary>
public sealed record AuditorOptionsResponse(
    IReadOnlyList<string> Cities,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Regions,
    IReadOnlyList<string> LeaveTypes,
    IReadOnlyList<string> EducationLevels,
    IReadOnlyList<string> PastAuditRoles,
    IReadOnlyList<SchemeOption> Schemes,
    IReadOnlyList<FirmOption> Firms,
    IReadOnlyList<CompanyOption> Companies,
    DateOnly Today);

public sealed record FirmAuditor(Guid Id, string FullName, string BaseCity, string Status);

/// <param name="Status">Active or Ended.</param>
public sealed record AuditFirmResponse(
    Guid Id,
    string Name,
    string City,
    string TaxId,
    string ContactName,
    string Phone,
    string Email,
    string Status,
    DateOnly ContractFrom,
    DateOnly ContractTo,
    string? ContractFileName,
    IReadOnlyList<FirmAuditor> Auditors);

public sealed record AuditFirmListResponse(IReadOnlyList<AuditFirmResponse> Items, bool CanCreate, bool CanUpdate, DateOnly Today);

public sealed record AuditFirmRequest(
    string? Name,
    string? City,
    string? TaxId,
    string? ContactName,
    string? Phone,
    string? Email,
    string? Status,
    DateOnly? ContractFrom,
    DateOnly? ContractTo);

public sealed record ConductSectionLine(string? Heading, string? Text);

/// <param name="Employment">FullTime, Freelancer or Contract.</param>
/// <param name="AcceptedAt">Null while the version in force is not accepted.</param>
public sealed record ConductAcceptance(Guid AuditorId, string FullName, string Employment, DateTimeOffset? AcceptedAt);

/// <summary>The code of conduct in force.</summary>
/// <param name="Acceptances">Every auditor whose engagement has not ended. Empty for an auditor reading their own copy.</param>
/// <param name="Mine">The reader's own acceptance, when the reader is an auditor.</param>
public sealed record ConductResponse(
    string Version,
    DateOnly InForceFrom,
    IReadOnlyList<ConductSectionLine> Sections,
    IReadOnlyList<ConductAcceptance> Acceptances,
    ConductAcceptance? Mine,
    bool CanPublish,
    bool CanRemind);

public sealed record PublishConductRequest(string? Version, IReadOnlyList<ConductSectionLine>? Sections);

/// <param name="FullName">Typed by the auditor as their signature.</param>
public sealed record AcceptConductRequest(string? FullName, bool Agreed);

public sealed record ReminderResponse(int Auditors);
