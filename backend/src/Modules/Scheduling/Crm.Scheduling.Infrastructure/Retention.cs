using Crm.Scheduling.Domain;
using Crm.Scheduling.Infrastructure.Persistence;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Retention;
using Microsoft.EntityFrameworkCore;

namespace Crm.Scheduling.Infrastructure;

/// <summary>
/// Removes audits that ended long ago, with everything that belongs to them. An audit that still owes its auditor
/// money is kept. The quotation and the invoice stay in the clients module.
/// </summary>
internal sealed class AuditRetention(SchedulingDbContext db, IFileStore files, TimeProvider clock) : IRetentionTask
{
    public RetentionKind Kind => RetentionKind.AuditRecords;

    public async Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken)
    {
        var old = await db.Audits.AsNoTracking()
            .Where(a => (a.Status == AuditStatus.Closed || a.Status == AuditStatus.Cancelled)
                && a.History.Any() && a.History.All(h => h.At < before)
                && !db.Payables.Any(p => p.AuditId == a.Id && p.Status != PayableStatus.Paid))
            .Select(a => new { a.Id, a.Number, a.ProformaId })
            .ToListAsync(cancellationToken);
        var gone = new List<Guid>();
        foreach (var audit in old)
        {
            var id = audit.Id;
            gone.AddRange(await db.Expenses.Where(e => e.AuditId == id).Select(e => e.ReceiptFileId).ToListAsync(cancellationToken));
            gone.AddRange(await db.PortalRecords.Where(r => r.AuditId == id && r.ReportFileId != null).Select(r => r.ReportFileId!.Value).ToListAsync(cancellationToken));
            gone.AddRange(await db.Reviews.Where(r => r.AuditId == id && r.DraftFileId != null).Select(r => r.DraftFileId!.Value).ToListAsync(cancellationToken));

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.Payables.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Expenses.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Findings.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Reviews.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.PortalRecords.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Visits.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Offers.Where(x => x.AuditId == id).ExecuteDeleteAsync(cancellationToken);
            await db.Audits.Where(x => x.Id == id).ExecuteDeleteAsync(cancellationToken);

            // Its proforma is still paid, so without this note the audit would be opened again.
            db.RemovedAudits.Add(new RemovedAudit { ProformaId = audit.ProformaId, Number = audit.Number, RemovedAt = clock.GetUtcNow() });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        foreach (var fileId in gone)
        {
            await files.DeleteAsync(fileId, cancellationToken);
        }

        return old.Count;
    }
}

/// <summary>Takes the place out of old visits. The times and how far away the auditor was stay with the audit.</summary>
internal sealed class CheckInRetention(SchedulingDbContext db) : IRetentionTask
{
    public RetentionKind Kind => RetentionKind.GpsCheckIns;

    public Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken) =>
        db.Visits
            .Where(v => v.CheckInAt < before && (v.CheckOutAt == null || v.CheckOutAt < before) && (v.CheckInLatitude != null || v.CheckOutLatitude != null))
            .ExecuteUpdateAsync(
                v => v.SetProperty(x => x.CheckInLatitude, (double?)null).SetProperty(x => x.CheckInLongitude, (double?)null)
                    .SetProperty(x => x.CheckOutLatitude, (double?)null).SetProperty(x => x.CheckOutLongitude, (double?)null),
                cancellationToken);
}
