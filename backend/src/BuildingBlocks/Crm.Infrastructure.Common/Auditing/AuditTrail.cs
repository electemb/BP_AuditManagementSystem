using Crm.Infrastructure.Common.Persistence;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.Http;

namespace Crm.Infrastructure.Common.Auditing;

/// <summary>A row of the audit log. Rows are only ever added.</summary>
public sealed class AuditEntry
{
    private AuditEntry()
    {
    }

    public Guid Id { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? ActorId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    public string EntityName { get; private set; } = string.Empty;

    public string? Detail { get; private set; }

    public string? Reason { get; private set; }

    public string? IpAddress { get; private set; }

    public static AuditEntry From(AuditRecord record, Guid? actorId, string? ipAddress, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        OccurredAt = now,
        ActorId = actorId,
        Action = record.Action,
        EntityType = record.EntityType,
        EntityId = record.EntityId,
        EntityName = record.EntityName,
        Detail = record.Detail,
        Reason = record.Reason,
        IpAddress = ipAddress,
    };
}

/// <summary>
/// Writes each entry in its own small transaction, after the change it describes has been
/// saved. An outbox will make the two atomic when background jobs are introduced.
/// </summary>
internal sealed class AuditTrail(SharedDbContext db, ICurrentUser currentUser, IHttpContextAccessor http, TimeProvider clock)
    : IAuditTrail
{
    public async Task WriteAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        var address = http.HttpContext?.Connection.RemoteIpAddress?.ToString();
        db.AuditEntries.Add(AuditEntry.From(record, currentUser.UserId, address, clock.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }
}
