using Crm.Portals.Application;
using Crm.Portals.Domain;
using Crm.Portals.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Crm.Portals.Infrastructure;

internal sealed class SchemeRepository(PortalsDbContext db) : ISchemeRepository
{
    public void Add(Scheme scheme) => db.Schemes.Add(scheme);

    public Task<Scheme?> FindAsync(Guid id, CancellationToken cancellationToken) => db.Schemes.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Scheme>> ListAsync(CancellationToken cancellationToken) =>
        await db.Schemes.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(cancellationToken);

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
