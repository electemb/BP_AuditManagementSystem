using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Crm.Infrastructure.Common.Persistence;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Retention;
using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Common.Auditing;

/// <summary>
/// A row of the audit log. Rows are only ever added. Each carries a fingerprint of itself and of the
/// row before it, so a row that is changed or taken out no longer fits its neighbours.
/// </summary>
public sealed class AuditEntry
{
    public const int HashLength = 64;

    private AuditEntry()
    {
    }

    public Guid Id { get; private set; }

    public long Number { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? ActorId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    public string EntityName { get; private set; } = string.Empty;

    public string? Detail { get; private set; }

    public string? Reason { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>The fingerprint of the row before this one. Empty for the first.</summary>
    public string PreviousHash { get; private set; } = string.Empty;

    /// <summary>Empty only for rows from before the log was chained, until the application has started once.</summary>
    public string Hash { get; private set; } = string.Empty;

    public static AuditEntry From(AuditRecord record, Guid? actorId, string? ipAddress, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),

        // The database keeps microseconds. Anything finer would be lost, and the fingerprint would not match.
        OccurredAt = new DateTimeOffset(now.UtcTicks - (now.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero),
        ActorId = actorId,
        Action = record.Action,
        EntityType = record.EntityType,
        EntityId = record.EntityId,
        EntityName = record.EntityName,
        Detail = record.Detail,
        Reason = record.Reason,
        IpAddress = ipAddress,
    };

    public void Chain(long number, string previousHash)
    {
        Number = number;
        PreviousHash = previousHash;
        Hash = ComputeHash();
    }

    public string ComputeHash()
    {
        // Every part is written with its length, so text cannot be moved from one field to the next unnoticed.
        var text = new StringBuilder();
        foreach (var part in new[]
                 {
                     PreviousHash, Number.ToString(CultureInfo.InvariantCulture), Id.ToString(), OccurredAt.UtcTicks.ToString(CultureInfo.InvariantCulture),
                     ActorId?.ToString(), Action, EntityType, EntityId?.ToString(), EntityName, Detail, Reason, IpAddress,
                 })
        {
            text.Append(CultureInfo.InvariantCulture, $"{part?.Length ?? -1}:{part};");
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}

/// <summary>
/// Writes each entry in its own small transaction, after the change it describes has been
/// saved. An outbox will make the two atomic when background jobs are introduced.
/// </summary>
internal sealed class AuditTrail(SharedDbContext db, ICurrentUser currentUser, IHttpContextAccessor http, TimeProvider clock)
    : IAuditTrail, IAuditLogReader
{
    private const int BatchSize = 5_000;

    public async Task WriteAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        var address = http.HttpContext?.Connection.RemoteIpAddress?.ToString();
        var entry = AuditEntry.From(record, currentUser.UserId, address, clock.GetUtcNow());

        // One writer at a time, so that each entry follows the last one.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(cancellationToken);
        var last = await db.AuditEntries.AsNoTracking()
            .OrderByDescending(e => e.Number).Select(e => new { e.Number, e.Hash }).FirstOrDefaultAsync(cancellationToken);
        entry.Chain((last?.Number ?? 0) + 1, last?.Hash ?? string.Empty);
        db.AuditEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLogLine>> ListAsync(DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken cancellationToken) =>
        await db.AuditEntries.AsNoTracking()
            .Where(e => e.OccurredAt >= from && e.OccurredAt < until)
            .OrderByDescending(e => e.Number)
            .Take(limit)
            .Select(e => new AuditLogLine(e.Id, e.Number, e.OccurredAt, e.ActorId, e.Action, e.EntityType, e.EntityName, e.Detail, e.Reason, e.IpAddress))
            .ToListAsync(cancellationToken);

    public async Task<AuditLogCheck> CheckAsync(CancellationToken cancellationToken)
    {
        // The oldest entries are removed when their time is up, so the log may start later than number 1.
        long read = 0;
        AuditEntry? before = null;
        while (true)
        {
            var after = before?.Number ?? 0;
            var batch = await db.AuditEntries.AsNoTracking().Where(e => e.Number > after).OrderBy(e => e.Number).Take(BatchSize).ToListAsync(cancellationToken);
            foreach (var entry in batch)
            {
                if (entry.Hash != entry.ComputeHash() || (before is not null && (entry.PreviousHash != before.Hash || entry.Number != before.Number + 1)))
                {
                    return new AuditLogCheck(read, entry.Number);
                }

                before = entry;
                read++;
            }

            if (batch.Count < BatchSize)
            {
                return new AuditLogCheck(read, null);
            }
        }
    }

    /// <summary>Gives the entries from before the log was chained their fingerprints. Does nothing once the first entry has one.</summary>
    internal static async Task ChainExistingAsync(SharedDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(db, cancellationToken);
        var first = await db.AuditEntries.AsNoTracking().OrderBy(e => e.Number).Select(e => e.Hash).FirstOrDefaultAsync(cancellationToken);
        if (first is not { Length: 0 })
        {
            return;
        }

        var previous = string.Empty;
        long number = 0;
        while (true)
        {
            var batch = await db.AuditEntries.Where(e => e.Number > number).OrderBy(e => e.Number).Take(BatchSize).ToListAsync(cancellationToken);
            foreach (var entry in batch)
            {
                entry.Chain(entry.Number, previous);
                previous = entry.Hash;
                number = entry.Number;
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            if (batch.Count < BatchSize)
            {
                break;
            }
        }

        await transaction.CommitAsync(cancellationToken);
    }

    internal static Task LockAsync(SharedDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('shared.audit_entries'))", cancellationToken);

    private Task LockAsync(CancellationToken cancellationToken) => LockAsync(db, cancellationToken);
}

/// <summary>Removes the oldest entries of the audit log. The newest entry always stays, so the numbering goes on.</summary>
internal sealed class AuditLogRetention(SharedDbContext db) : IRetentionTask
{
    public RetentionKind Kind => RetentionKind.AuditLog;

    public async Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken)
    {
        // By number, not by time, so nothing is ever taken out of the middle.
        var keepFrom = await db.AuditEntries.Where(e => e.OccurredAt >= before).MinAsync(e => (long?)e.Number, cancellationToken)
            ?? await db.AuditEntries.MaxAsync(e => (long?)e.Number, cancellationToken)
            ?? 0;
        return await db.AuditEntries.Where(e => e.Number < keepFrom).ExecuteDeleteAsync(cancellationToken);
    }
}
