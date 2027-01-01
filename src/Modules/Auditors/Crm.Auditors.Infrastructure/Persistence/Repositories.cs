using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Domain;
using Microsoft.EntityFrameworkCore;

namespace Crm.Auditors.Infrastructure.Persistence;

internal sealed class AuditorRepository(AuditorsDbContext db) : IAuditorRepository
{
    public void Add(Auditor auditor) => db.Auditors.Add(auditor);

    public Task<Auditor?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Auditors.Include(a => a.Qualifications).Include(a => a.Conflicts).Include(a => a.Availability).AsSplitQuery()
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Auditor>> ListAsync(CancellationToken cancellationToken) =>
        await db.Auditors.AsNoTracking().Include(a => a.Qualifications).OrderBy(a => a.FullName).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Auditor>> ListFullAsync(CancellationToken cancellationToken) =>
        await db.Auditors.AsNoTracking().Include(a => a.Qualifications).Include(a => a.Conflicts).Include(a => a.Availability).AsSplitQuery()
            .OrderBy(a => a.FullName).ToListAsync(cancellationToken);

    public Task<bool> EmailTakenAsync(string email, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Auditors.AnyAsync(a => a.Email == email && a.Id != exceptId, cancellationToken);
}

internal sealed class AuditFirmRepository(AuditorsDbContext db) : IAuditFirmRepository
{
    public void Add(AuditFirm firm) => db.AuditFirms.Add(firm);

    public Task<AuditFirm?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.AuditFirms.SingleOrDefaultAsync(f => f.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AuditFirm>> ListAsync(CancellationToken cancellationToken) =>
        await db.AuditFirms.AsNoTracking().OrderBy(f => f.Name).ToListAsync(cancellationToken);

    public Task<bool> NameTakenAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
        db.AuditFirms.AnyAsync(f => EF.Functions.ILike(f.Name, name.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")) && f.Id != exceptId, cancellationToken);
}
