using Crm.Clients.Infrastructure.Persistence;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Retention;
using Microsoft.EntityFrameworkCore;

namespace Crm.Clients.Infrastructure;

/// <summary>Removes the KYC documents of clients who asked for no audit since. A client that is still active keeps them.</summary>
internal sealed class KycRetention(ClientsDbContext db, IFileStore files) : IRetentionTask
{
    public RetentionKind Kind => RetentionKind.KycDocuments;

    public async Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken)
    {
        var old = await db.Companies.AsNoTracking()
            .Where(c => !db.Enrollments.Any(e => (e.CompanyId == c.Id || e.PayingCompanyId == c.Id) && e.CreatedAt >= before))
            .SelectMany(c => c.KycDocuments.Where(d => d.UploadedAt < before))
            .Select(d => new { d.Id, d.FileId })
            .ToListAsync(cancellationToken);
        var ids = old.Select(d => d.Id).ToList();
        await db.Set<Domain.Companies.KycDocument>().Where(d => ids.Contains(d.Id)).ExecuteDeleteAsync(cancellationToken);
        foreach (var document in old)
        {
            await files.DeleteAsync(document.FileId, cancellationToken);
        }

        return old.Count;
    }
}

/// <summary>Takes the person out of leads that nothing happened to, and keeps the business for the figures. Or deletes them.</summary>
internal sealed class LeadRetention(ClientsDbContext db) : IRetentionTask
{
    public RetentionKind Kind => RetentionKind.LeadContacts;

    public async Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken)
    {
        var old = db.Leads.Where(l => l.UpdatedAt < before);
        if (!anonymise)
        {
            return await old.ExecuteDeleteAsync(cancellationToken);
        }

        // A lead without a phone number has been done already: every lead is made with one.
        var ids = await old.Where(l => l.Phone != string.Empty).Select(l => l.Id).ToListAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Set<Domain.Leads.LeadActivity>().Where(a => ids.Contains(a.LeadId)).ExecuteUpdateAsync(a => a.SetProperty(x => x.Summary, "Removed"), cancellationToken);
        await db.Leads.Where(l => ids.Contains(l.Id)).ExecuteUpdateAsync(
            l => l.SetProperty(x => x.ContactName, (string?)null).SetProperty(x => x.JobTitle, (string?)null).SetProperty(x => x.Phone, string.Empty)
                .SetProperty(x => x.Email, (string?)null).SetProperty(x => x.Notes, (string?)null),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ids.Count;
    }
}

/// <summary>Old consents of clients who asked for no audit since. Anonymised, they still show that consent was asked for.</summary>
internal sealed class ConsentRetention(ClientsDbContext db) : IRetentionTask
{
    private const string Removed = "Removed";

    public RetentionKind Kind => RetentionKind.ConsentRecords;

    public Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken)
    {
        var old = db.Consents.Where(c => (c.WithdrawnAt ?? c.GrantedAt) < before && !db.Enrollments.Any(e => e.CompanyId == c.CompanyId && e.CreatedAt >= before));
        return anonymise
            ? old.Where(c => c.SubjectName != Removed).ExecuteUpdateAsync(
                c => c.SetProperty(x => x.SubjectName, Removed).SetProperty(x => x.IpAddress, (string?)null).SetProperty(x => x.UserAgent, (string?)null)
                    .SetProperty(x => x.WithdrawalNote, (string?)null),
                cancellationToken)
            : old.ExecuteDeleteAsync(cancellationToken);
    }
}
