namespace Crm.Clients.Contracts;

/// <param name="Phone">Send the masked value back unchanged to keep the stored number.</param>
/// <param name="Consent">The contact agreed to their details being kept. Required to create a lead.</param>
/// <param name="Stage">New, Contacted, Qualified or Lost. Converted is set by creating an enrollment.</param>
public sealed record LeadRequest(
    string BusinessName,
    string? SchemeCode,
    string? Source,
    string? Country,
    string? City,
    int? Workers,
    decimal? EstimatedValue,
    string? ContactName,
    string? JobTitle,
    string Phone,
    string? Email,
    bool Consent,
    Guid? OwnerId,
    string Stage,
    string? LostReason,
    DateOnly? NextFollowUpOn,
    string? Notes);

/// <param name="Phone">Masked. Use the reveal endpoint, with a reason, to see it in full.</param>
/// <param name="CanUnmask">Whether the caller may reveal this lead's phone and email.</param>
/// <param name="Activities">Newest first. Present only when a single lead is read.</param>
public sealed record LeadResponse(
    Guid Id,
    string BusinessName,
    string? SchemeCode,
    string? Source,
    string? Country,
    string? City,
    int? Workers,
    decimal? EstimatedValue,
    string? ContactName,
    string? JobTitle,
    string Phone,
    string Email,
    bool CanUnmask,
    Guid? OwnerId,
    string? OwnerName,
    string Stage,
    string? LostReason,
    DateOnly? NextFollowUpOn,
    string? Notes,
    DateTimeOffset ConsentAt,
    string ConsentNoticeVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<LeadActivityResponse>? Activities = null);

public sealed record LeadActivityResponse(Guid Id, string Type, DateOnly OccurredOn, string Summary, string? RecordedByName);

/// <param name="Type">Call, Meeting or Note.</param>
/// <param name="Stage">Optional: move the lead to New, Contacted or Qualified at the same time.</param>
public sealed record LogActivityRequest(string Type, DateOnly OccurredOn, string Summary, DateOnly? NextFollowUpOn, string? Stage);

public sealed record MoveLeadRequest(string Stage, string? LostReason);

public sealed record SetFollowUpRequest(DateOnly NextFollowUpOn);

public sealed record AssignLeadsRequest(IReadOnlyList<Guid> LeadIds, Guid OwnerId);

/// <param name="Field">phone or email.</param>
public sealed record RevealRequest(string Field, string Reason);

public sealed record ReasonRequest(string Reason);

public sealed record RevealResponse(string Value);
