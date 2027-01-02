using Crm.Auditors.Domain;

namespace Crm.Auditors.Application.Abstractions;

public interface IAuditorsUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IAuditorRepository
{
    void Add(Auditor auditor);

    /// <summary>The auditor with everything recorded about them, tracked.</summary>
    Task<Auditor?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every auditor with their qualifications, by name. Read-only.</summary>
    Task<IReadOnlyList<Auditor>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Every auditor with qualifications, conflicts and availability. Read-only.</summary>
    Task<IReadOnlyList<Auditor>> ListFullAsync(CancellationToken cancellationToken);

    /// <summary>The auditor behind a sign-in account, tracked. Null when the user is not an auditor.</summary>
    Task<Auditor?> FindByUserAsync(Guid userId, CancellationToken cancellationToken);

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

public interface IConductRepository
{
    void Add(CodeOfConduct conduct);

    /// <summary>The version in force: the one published last. Read-only.</summary>
    Task<CodeOfConduct> CurrentAsync(CancellationToken cancellationToken);

    Task<bool> VersionExistsAsync(string version, CancellationToken cancellationToken);
}
