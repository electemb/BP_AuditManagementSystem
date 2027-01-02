namespace Crm.Administration.Contracts;

/// <param name="DateRule">Internal, NoDate, AnnouncedOnly or WindowOnly.</param>
/// <param name="Fields">The fields the wording may use, such as facility for {{facility}}.</param>
public sealed record MessageTemplateResponse(
    Guid Id,
    string EventName,
    string SentTo,
    string DateRule,
    IReadOnlyList<string> Channels,
    string Subject,
    string Body,
    bool Enabled,
    IReadOnlyList<string> Fields,
    DateTimeOffset? UpdatedAt);

public sealed record MessageTemplateListResponse(IReadOnlyList<MessageTemplateResponse> Items, IReadOnlyList<string> Channels, bool CanManage);

public sealed record MessageTemplateRequest(IReadOnlyList<string>? Channels, string? Subject, string? Body, bool Enabled);

public sealed record SwitchRequest(bool Enabled);

/// <param name="Kind">AuditRecords, AuditLog, GpsCheckIns, KycDocuments, LeadContacts, AuditorBankDetails or ConsentRecords.</param>
/// <param name="Unit">Months or Years.</param>
/// <param name="Action">Delete or Anonymise.</param>
/// <param name="Actions">What can be chosen for this kind.</param>
/// <param name="LastRemoved">Null when it never ran, or when the last run failed.</param>
public sealed record RetentionPolicyResponse(
    Guid Id, string Kind, int KeepFor, string Unit, string Action, IReadOnlyList<string> Actions, DateOnly? LastRunOn, int? LastRemoved);

/// <param name="JobEnabled">The nightly job is switched on. Until then nothing is removed.</param>
public sealed record RetentionListResponse(IReadOnlyList<RetentionPolicyResponse> Items, bool JobEnabled);

public sealed record RetentionPolicyRequest(int? KeepFor, string? Unit, string? Action);

/// <param name="Number">The place in the chained log. Null for a sign-in, which is kept in a list of its own.</param>
public sealed record AuditLogItem(
    Guid Id,
    long? Number,
    DateTimeOffset OccurredAt,
    string Person,
    string? Role,
    string Action,
    string EntityType,
    string EntityName,
    string? Detail,
    string? Reason,
    string? IpAddress);

/// <param name="Truncated">There were more entries in the period than are shown.</param>
public sealed record AuditLogResponse(IReadOnlyList<AuditLogItem> Items, DateOnly From, DateOnly To, bool Truncated);

public sealed record AuditLogCheckResponse(long Entries, long? BrokenAt);
