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
            .Where(a => a.AuditorId == auditorId && (a.Status == AuditStatus.Scheduled || a.Status == AuditStatus.InProgress))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Audit>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken) =>
        await db.Audits.AsNoTracking().Include(a => a.Schedule)
            .Where(a => a.AuditorId == auditorId && a.Status != AuditStatus.Cancelled)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AuditEvent>> ListHistoryAsync(Guid auditId, CancellationToken cancellationToken) =>
        await db.Set<AuditEvent>().AsNoTracking().Where(e => e.AuditId == auditId).OrderBy(e => e.At).ThenBy(e => e.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountReschedulesAsync(CancellationToken cancellationToken) =>
        await db.Set<AuditEvent>().Where(e => e.Kind == AuditEventKind.Rescheduled)
            .GroupBy(e => e.AuditId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListProformaIdsAsync(CancellationToken cancellationToken) =>
        (await db.Audits.Select(a => a.ProformaId).Union(db.RemovedAudits.Select(r => r.ProformaId)).ToListAsync(cancellationToken)).ToHashSet();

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

internal sealed class VisitRepository(SchedulingDbContext db) : IVisitRepository
{
    public void Add(Visit visit) => db.Visits.Add(visit);

    public Task<Visit?> FindForAuditAsync(Guid auditId, CancellationToken cancellationToken) =>
        db.Visits.SingleOrDefaultAsync(v => v.AuditId == auditId, cancellationToken);

    public async Task<IReadOnlyList<Visit>> ListAsync(CancellationToken cancellationToken) =>
        await db.Visits.AsNoTracking().OrderByDescending(v => v.CheckInAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Visit>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken) =>
        await db.Visits.AsNoTracking().Where(v => v.AuditorId == auditorId).OrderByDescending(v => v.CheckInAt).ToListAsync(cancellationToken);
}

internal sealed class ExpenseRepository(SchedulingDbContext db) : IExpenseRepository
{
    public void Add(Expense expense) => db.Expenses.Add(expense);

    public Task<Expense?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Expenses.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Expense>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Expenses.Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Expense>> ListAsync(CancellationToken cancellationToken) =>
        await db.Expenses.AsNoTracking().OrderByDescending(e => e.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Expense>> ListForAuditAsync(Guid auditId, CancellationToken cancellationToken) =>
        await db.Expenses.AsNoTracking().Where(e => e.AuditId == auditId).OrderByDescending(e => e.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Expense>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken) =>
        await db.Expenses.AsNoTracking().Where(e => e.AuditorId == auditorId).OrderByDescending(e => e.CreatedAt).ToListAsync(cancellationToken);
}

internal sealed class ReviewRepository(SchedulingDbContext db) : IReviewRepository
{
    public void Add(AuditReview review) => db.Reviews.Add(review);

    public Task<AuditReview?> FindAsync(Guid auditId, CancellationToken cancellationToken) =>
        db.Reviews.SingleOrDefaultAsync(r => r.AuditId == auditId, cancellationToken);

    public async Task<IReadOnlyList<AuditReview>> ListAsync(CancellationToken cancellationToken) =>
        await db.Reviews.AsNoTracking().OrderByDescending(r => r.SentAt).ToListAsync(cancellationToken);
}

internal sealed class PortalRepository(SchedulingDbContext db) : IPortalRepository
{
    public void Add(PortalRecord record) => db.PortalRecords.Add(record);

    public Task<PortalRecord?> FindAsync(Guid auditId, CancellationToken cancellationToken) =>
        db.PortalRecords.Include(r => r.Steps).SingleOrDefaultAsync(r => r.AuditId == auditId, cancellationToken);

    public Task<PortalRecord?> FindByLinkAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.PortalRecords.AsNoTracking().SingleOrDefaultAsync(r => r.ReportLinkHash == tokenHash, cancellationToken);

    public async Task<IReadOnlyList<PortalRecord>> ListAsync(CancellationToken cancellationToken) =>
        await db.PortalRecords.AsNoTracking().ToListAsync(cancellationToken);
}

internal sealed class FindingRepository(SchedulingDbContext db) : IFindingRepository
{
    private IQueryable<Finding> ByDueDate => db.Findings.AsNoTracking().OrderBy(f => f.DueOn).ThenBy(f => f.Number);

    public void Add(Finding finding) => db.Findings.Add(finding);

    public Task<Finding?> FindAsync(Guid id, CancellationToken cancellationToken) => db.Findings.SingleOrDefaultAsync(f => f.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Finding>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Findings.Where(f => ids.Contains(f.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Finding>> ListAsync(CancellationToken cancellationToken) => await ByDueDate.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Finding>> ListForAuditAsync(Guid auditId, CancellationToken cancellationToken) =>
        await ByDueDate.Where(f => f.AuditId == auditId).ToListAsync(cancellationToken);
}

internal sealed class PayableRepository(SchedulingDbContext db) : IPayableRepository
{
    private IQueryable<Payable> Newest => db.Payables.AsNoTracking().OrderByDescending(p => p.RaisedOn).ThenByDescending(p => p.Number);

    public void Add(Payable payable) => db.Payables.Add(payable);

    public Task<Payable?> FindAsync(Guid id, CancellationToken cancellationToken) => db.Payables.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Payable?> FindForAuditAsync(Guid auditId, CancellationToken cancellationToken) =>
        db.Payables.SingleOrDefaultAsync(p => p.AuditId == auditId, cancellationToken);

    public async Task<IReadOnlyList<Payable>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Payables.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Payable>> ListAsync(CancellationToken cancellationToken) => await Newest.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Payable>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken) =>
        await Newest.Where(p => p.AuditorId == auditorId).ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListAuditIdsAsync(CancellationToken cancellationToken) =>
        await db.Payables.Select(p => p.AuditId).ToHashSetAsync(cancellationToken);
}
