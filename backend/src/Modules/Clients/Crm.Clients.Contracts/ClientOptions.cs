namespace Crm.Clients.Contracts;

public sealed record OwnerOption(Guid Id, string Name);

public sealed record SchemeOption(string Code, string Name, string PortalName, string FacilityIdLabel, bool IsLive);

public sealed record CompanyOption(Guid Id, string Name, string Relationship);

/// <summary>Everything the lead, company and facility forms offer to choose from.</summary>
public sealed record ClientOptionsResponse(
    IReadOnlyList<OwnerOption> Owners,
    IReadOnlyList<SchemeOption> Schemes,
    IReadOnlyList<CompanyOption> Companies,
    IReadOnlyList<string> LeadSources,
    IReadOnlyList<string> LostReasons,
    IReadOnlyList<string> Countries,
    IReadOnlyList<string> IndianStates,
    IReadOnlyList<string> EuCountries,
    IReadOnlyList<string> ContactRoles,
    IReadOnlyList<string> KycDocumentTypes,
    IReadOnlyList<string> FacilityTypes,
    IReadOnlyList<string> Processes,
    IReadOnlyList<string> ConsentChannels,
    string PrivacyNoticeVersion);
