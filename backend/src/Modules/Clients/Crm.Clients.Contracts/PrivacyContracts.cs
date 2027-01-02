namespace Crm.Clients.Contracts;

/// <param name="Purpose">AuditServices, ShareReportWithBrand or Marketing.</param>
/// <param name="WithdrawalNote">How the person asked to withdraw it.</param>
public sealed record ConsentRegisterLine(
    Guid Id,
    string SubjectName,
    Guid CompanyId,
    string CompanyName,
    string Purpose,
    string NoticeVersion,
    string Channel,
    string? IpAddress,
    DateTimeOffset GrantedAt,
    DateTimeOffset? WithdrawnAt,
    string? WithdrawalNote);

/// <param name="Token">Shown once. Only its hash is stored.</param>
public sealed record ConsentLinkResponse(string Token, string SubjectName, DateTimeOffset ExpiresAt);

/// <param name="Status">InProgress or Completed.</param>
/// <param name="Outcome">What was done. Null until it is completed.</param>
/// <param name="FromClientLink">The person asked through their own link, so nobody has checked who they are yet.</param>
public sealed record DataRequestLine(
    Guid Id,
    string Number,
    string Type,
    string PersonName,
    Guid CompanyId,
    string CompanyName,
    DateOnly ReceivedOn,
    DateOnly DueOn,
    bool IdentityChecked,
    string Details,
    string Status,
    DateOnly? CompletedOn,
    string? Outcome,
    string? CompletedByName,
    bool FromClientLink);

public sealed record DataRequestListResponse(IReadOnlyList<DataRequestLine> Items, IReadOnlyList<CompanyOption> Companies, DateOnly Today);

public sealed record DataRequestRequest(string? Type, string? PersonName, Guid? CompanyId, DateOnly? ReceivedOn, bool IdentityChecked, string? Details);

public sealed record CompleteDataRequestRequest(string? Outcome, bool IdentityChecked);

/// <summary>One fact held about a person, for the copy they asked for.</summary>
public sealed record PersonalDataItem(string Record, string Field, string Value);

public sealed record PersonalDataExport(string Number, string PersonName, IReadOnlyList<PersonalDataItem> Items);

/// <summary>What a person sees through their own link.</summary>
public sealed record ClientConsentPage(string SubjectName, string CompanyName, IReadOnlyList<ConsentResponse> Consents);

public sealed record ClientDataRequest(string? Type, string? Details);

public sealed record ClientDataRequestReceipt(string Number, DateOnly DueOn);
