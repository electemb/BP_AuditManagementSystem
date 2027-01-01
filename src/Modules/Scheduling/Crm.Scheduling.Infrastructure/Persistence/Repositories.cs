using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Domain;
using Microsoft.EntityFrameworkCore;

namespace Crm.Scheduling.Infrastructure.Persistence;

internal sealed class AuditRepository(SchedulingDbContext db) : IAuditRepository
{
    public void Add(Audit audit) => db.Audits.Add(audit);

    public void Add(AuditScheduleChange change) => db.ScheduleChanges.Add(change);

    public Task<Audit?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Audits.Include(a => a.Schedule).SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Audit>> ListAsync(AuditStatus? status, CancellationToken cancellationToken) =>
        await db.Audits.AsNoTracking().Include(a => a.Schedule)
            .Where(a => status == null || a.Status == status)
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Number)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Audit>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        ids.Count == 0
            ? []
            : await db.Audits.AsNoTracking().Include(a => a.Schedule).Where(a => ids.Contains(a.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Audit>> ListBookedAsync(Guid auditorId, CancellationToken cancellationToken) =>
        await db.Audits.AsNoTracking().Include(a => a.Schedule)
            .Where(a => a.AuditorId == auditorId && a.Status == AuditStatus.Scheduled)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListProformaIdsAsync(CancellationToken cancellationToken) =>
        (await db.Audits.AsNoTracking().Select(a => a.ProformaId).ToListAsync(cancellationToken)).ToHashSet();

    public async Task<int> NextNumberAsync(string series, int year, CancellationToken cancellationToken)
    {
        // One statement, so two people saving at the same moment cannot get the same number.
        var next = await db.Database
            .SqlQuery<int>($"""
                INSERT INTO scheduling.number_counters (series, year, last_number) VALUES ({series}, {year}, 1)
                ON CONFLICT (series, year) DO UPDATE SET last_number = scheduling.number_counters.last_number + 1
                RETURNING last_number AS "Value"
                """)
            .ToListAsync(cancellationToken);
        return next[0];
    }
}

internal sealed class OfferRepository(SchedulingDbContext db) : IOfferRepository
{
    public void Add(Offer offer) => db.Offers.Add(offer);

    public Task<Offer?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Offers.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Offer>> ListAsync(CancellationToken cancellationToken) =>
        await db.Offers.AsNoTracking().OrderByDescending(o => o.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Offer>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken) =>
        await db.Offers.AsNoTracking().Where(o => o.AuditorId == auditorId).OrderByDescending(o => o.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Offer>> ListForAuditAsync(Guid auditId, CancellationToken cancellationToken) =>
        await db.Offers.Where(o => o.AuditId == auditId).OrderByDescending(o => o.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Offer>> ListOpenAsync(CancellationToken cancellationToken) =>
        await db.Offers.Where(o => o.Status == OfferStatus.Offered).ToListAsync(cancellationToken);
}

internal sealed class AllocationSettingsRepository(SchedulingDbContext db) : IAllocationSettingsRepository
{
    public void Add(AllocationSettings settings) => db.Settings.Add(settings);

    public Task<AllocationSettings?> FindAsync(CancellationToken cancellationToken) =>
        db.Settings.SingleOrDefaultAsync(s => s.Id == AllocationSettings.SingletonId, cancellationToken);
}
