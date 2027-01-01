using Crm.Auditors.Domain;

namespace Crm.Auditors.Application.Abstractions;

public interface IAuditorsUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IAuditorRepository
{
    void Add(Auditor auditor);

    /// <summary>The auditor with qualifications, conflicts and availability, tracked.</summary>
    Task<Auditor?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every auditor with their qualifications, by name. Read-only.</summary>
    Task<IReadOnlyList<Auditor>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Every auditor with qualifications, conflicts and availability. Read-only.</summary>
    Task<IReadOnlyList<Auditor>> ListFullAsync(CancellationToken cancellationToken);

    /// <summary>Whether another auditor already uses the email.</summary>
    Task<bool> EmailTakenAsync(string email, Guid? exceptId, CancellationToken cancellationToken);
}

public interface IAuditFirmRepository
{
    void Add(AuditFirm firm);

    Task<AuditFirm?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every firm, by name. Read-only.</summary>
    Task<IReadOnlyList<AuditFirm>> ListAsync(CancellationToken cancellationToken);

    Task<bool> NameTakenAsync(string name, Guid? exceptId, CancellationToken cancellationToken);
}
