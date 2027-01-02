namespace Crm.SharedKernel.Auditing;

/// <param name="Number">The place of the entry in the log. Numbers have no gaps.</param>
/// <param name="ActorId">Null when the system or a person with no account did it.</param>
public sealed record AuditLogLine(
    Guid Id,
    long Number,
    DateTimeOffset OccurredAt,
    Guid? ActorId,
    string Action,
    string EntityType,
    string EntityName,
    string? Detail,
    string? Reason,
    string? IpAddress);

/// <param name="Entries">How many entries were read.</param>
/// <param name="BrokenAt">The number of the first entry that does not fit the one before it. Null when all do.</param>
public sealed record AuditLogCheck(long Entries, long? BrokenAt);

/// <summary>Reads the audit log. Nothing outside the log itself can change an entry.</summary>
public interface IAuditLogReader
{
    /// <summary>Entries in the period, newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<AuditLogLine>> ListAsync(DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken cancellationToken);

    /// <summary>Goes through the whole log and checks that no entry was changed or taken out.</summary>
    Task<AuditLogCheck> CheckAsync(CancellationToken cancellationToken);
}
