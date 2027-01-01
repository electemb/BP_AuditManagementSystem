namespace Crm.SharedKernel.Auditing;

/// <summary>One line of the audit log: who did what to which record, and why when a reason was asked for.</summary>
/// <param name="Action">Create, Update, Delete, Approve, Reveal or File view.</param>
/// <param name="EntityName">How a person would name the record, for example a company's trade name.</param>
public sealed record AuditRecord(
    string Action,
    string EntityType,
    string EntityName,
    Guid? EntityId = null,
    string? Detail = null,
    string? Reason = null);

/// <summary>Writes to the append-only audit log. The signed-in user and the time are added for you.</summary>
public interface IAuditTrail
{
    Task WriteAsync(AuditRecord record, CancellationToken cancellationToken);
}
