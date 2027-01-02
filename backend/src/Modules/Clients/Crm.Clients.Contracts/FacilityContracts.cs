namespace Crm.Clients.Contracts;

public sealed record PortalIdValue(string SchemeCode, string? Value);

public sealed record BlackoutValue(DateOnly StartsOn, DateOnly EndsOn, string? Reason);

public sealed record FacilityRequest(
    Guid CompanyId,
    string Name,
    string? Type,
    string? Products,
    int Workers,
    IReadOnlyList<string>? Processes,
    bool WastewaterTreatedOnSite,
    string? Address,
    string? City,
    string? PostalCode,
    double? Latitude,
    double? Longitude,
    IReadOnlyList<PortalIdValue>? PortalIds,
    IReadOnlyList<BlackoutValue>? Blackouts);

/// <param name="ManDays">Days on site for one audit, from the number of workers.</param>
public sealed record FacilityResponse(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    string Name,
    string? Type,
    string? Products,
    int Workers,
    int ManDays,
    IReadOnlyList<string> Processes,
    bool WastewaterTreatedOnSite,
    string? Address,
    string? City,
    string? PostalCode,
    double? Latitude,
    double? Longitude,
    IReadOnlyList<PortalIdValue> PortalIds,
    IReadOnlyList<BlackoutValue> Blackouts);
