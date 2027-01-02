using Crm.Scheduling.Domain;

namespace Crm.Scheduling.Application.Abstractions;

public interface ISchedulingUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves, unless someone else saved the same new rows, decided the same review or changed the same portal record, a moment earlier. In that case the
    /// pending changes are dropped and false is returned.
    /// </summary>
    Task<bool> TrySaveNewAsync(CancellationToken cancellationToken);
}

public interface IAuditRepository
{
    void Add(Audit audit);

    void Add(AuditScheduleChange change);

    /// <summary>The audit with its restricted date, tracked.</summary>
    Task<Audit?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Audits with their restricted dates, oldest first. Read-only.</summary>
    Task<IReadOnlyList<Audit>> ListAsync(AuditStatus? status, CancellationToken cancellationToken);

    Task<IReadOnlyList<Audit>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>The audits one auditor has taken and not been removed from, with their restricted dates. Read-only.</summary>
    Task<IReadOnlyList<Audit>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken);

    /// <summary>The audits one auditor is booked on or is at, with their restricted dates. Read-only.</summary>
    Task<IReadOnlyList<Audit>> ListBookedAsync(Guid auditorId, CancellationToken cancellationToken);

    /// <summary>What has happened to one audit, oldest first. Read-only.</summary>
    Task<IReadOnlyList<AuditEvent>> ListHistoryAsync(Guid auditId, CancellationToken cancellationToken);

    /// <summary>The proformas that already have an audit.</summary>
    Task<IReadOnlySet<Guid>> ListProformaIdsAsync(CancellationToken cancellationToken);

    /// <summary>The next number in a series, for example AUD in 2027, or OF with year 0.</summary>
    Task<int> NextNumberAsync(string series, int year, CancellationToken cancellationToken);
}

public interface IOfferRepository
{
    void Add(Offer offer);

    Task<Offer?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every offer, newest first. Read-only.</summary>
    Task<IReadOnlyList<Offer>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Every offer sent to one auditor, newest first. Read-only.</summary>
    Task<IReadOnlyList<Offer>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken);

    /// <summary>The offers of one audit, newest first, tracked.</summary>
    Task<IReadOnlyList<Offer>> ListForAuditAsync(Guid auditId, CancellationToken cancellationToken);

    /// <summary>Offers still waiting for a reply, tracked.</summary>
    Task<IReadOnlyList<Offer>> ListOpenAsync(CancellationToken cancellationToken);
}

public interface IAllocationSettingsRepository
{
    void Add(AllocationSettings settings);

    Task<AllocationSettings?> FindAsync(CancellationToken cancellationToken);
}

public interface IVisitRepository
{
    void Add(Visit visit);

    /// <summary>The visit of one audit, tracked.</summary>
    Task<Visit?> FindForAuditAsync(Guid auditId, CancellationToken cancellationToken);

    /// <summary>Every visit, latest arrival first. Read-only.</summary>
    Task<IReadOnlyList<Visit>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Visit>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken);
}

public interface IExpenseRepository
{
    void Add(Expense expense);

    Task<Expense?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The given expenses, tracked.</summary>
    Task<IReadOnlyList<Expense>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Every expense, newest first. Read-only.</summary>
    Task<IReadOnlyList<Expense>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Expense>> ListForAuditAsync(Guid auditId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Expense>> ListForAuditorAsync(Guid auditorId, CancellationToken cancellationToken);
}

/// <summary>The record of an audit on the portal of its scheme. There is at most one.</summary>
public interface IPortalRepository
{
    void Add(PortalRecord record);

    /// <summary>The portal record of one audit with the stages it reached, tracked.</summary>
    Task<PortalRecord?> FindAsync(Guid auditId, CancellationToken cancellationToken);

    /// <summary>The record whose client link has this hash. Read-only.</summary>
    Task<PortalRecord?> FindByLinkAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Every portal record, without the stages it reached. Read-only.</summary>
    Task<IReadOnlyList<PortalRecord>> ListAsync(CancellationToken cancellationToken);
}

/// <summary>The internal review of an audit. There is at most one.</summary>
public interface IReviewRepository
{
    void Add(AuditReview review);

    /// <summary>The review of one audit, tracked.</summary>
    Task<AuditReview?> FindAsync(Guid auditId, CancellationToken cancellationToken);

    /// <summary>Every review, latest sent first. Read-only.</summary>
    Task<IReadOnlyList<AuditReview>> ListAsync(CancellationToken cancellationToken);
}
