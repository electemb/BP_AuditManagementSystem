using Crm.Portals.Contracts;
using Crm.Portals.Domain;
using Crm.Portals.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Portals.Infrastructure;

internal sealed class SchemeDirectory(PortalsDbContext db) : ISchemeDirectory
{
    public async Task<IReadOnlyList<SchemeSummary>> ListAsync(CancellationToken cancellationToken) =>
    [
        .. (await db.Schemes.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(cancellationToken))
            .Select(s => new SchemeSummary(
                s.Code, s.Name, s.PortalName, s.PortalUrl, s.FacilityIdLabel, s.ReviewRequired, s.Stages, s.LateAfterDays, s.StoresReport,
                [.. s.Severities.Select(x => new SchemeSeveritySummary(x.Name, x.Days))], s.Status == SchemeStatus.Live)),
    ];
}
