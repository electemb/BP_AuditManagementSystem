using Crm.Portals.Contracts;
using Crm.Scheduling.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Scheduling.Infrastructure;

internal sealed class SchemeUsage(SchedulingDbContext db) : ISchemeUsage
{
    public async Task<IReadOnlyDictionary<string, int>> CountAuditsAsync(CancellationToken cancellationToken) =>
        await db.Audits.GroupBy(a => a.SchemeCode).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
}
