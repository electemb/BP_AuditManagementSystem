namespace Crm.Clients.Contracts;

/// <summary>An engagement whose advance is in, or covered by a credit exception, so its audit may be scheduled.</summary>
/// <param name="ManDays">Days on site, from the accepted quotation.</param>
public sealed record ClearedEngagement(
    Guid ProformaId,
    Guid AgreementId,
    Guid QuotationId,
    Guid EnrollmentId,
    Guid CompanyId,
    Guid PayingCompanyId,
    Guid FacilityId,
    string SchemeCode,
    int ManDays);

/// <summary>Days the facility is closed: a holiday or a shutdown.</summary>
public sealed record ClosedPeriod(DateOnly From, DateOnly To, string? Reason);

/// <summary>Where an audit takes place, and for whom.</summary>
/// <param name="CompanyName">The trade name.</param>
/// <param name="Address">Street address, city and postal code in one line. Null when none is on file.</param>
public sealed record AuditSite(
    Guid FacilityId,
    string FacilityName,
    string? City,
    string? Address,
    double? Latitude,
    double? Longitude,
    Guid CompanyId,
    string CompanyName,
    string CompanyLegalName,
    string Country,
    string? State,
    IReadOnlyList<ClosedPeriod> ClosedPeriods);

/// <summary>The first person on record at the company.</summary>
/// <param name="Phone">In full. Mask it before it is shown.</param>
public sealed record SiteContact(Guid Id, string Name, string Phone);

/// <param name="Decision">Go, GoWithConditions or NoGo. Null until it is decided.</param>
public sealed record ResearchOutcome(string Risk, string? Decision, string? Conditions);

/// <summary>What the client pays for an engagement, after the discount and before tax.</summary>
public sealed record EngagementFee(decimal Net, string Currency);

/// <summary>The commercial records behind one audit, and what is known of its facility.</summary>
/// <param name="ProformaStatus">Unpaid, PartPaid, Overdue or Paid.</param>
public sealed record AuditBackground(
    string EnrollmentNumber,
    string QuotationNumber,
    string ProformaNumber,
    string ProformaStatus,
    Guid? InvoiceId,
    string? InvoiceNumber,
    int Workers,
    IReadOnlyList<string> Processes,
    SiteContact? Contact,
    ResearchOutcome? Research);

/// <summary>What scheduling needs to know about clients: which audits are paid for, and where they are.</summary>
public interface ISchedulingFeed
{
    /// <summary>Every engagement that is cleared for scheduling, oldest first.</summary>
    Task<IReadOnlyList<ClearedEngagement>> ListClearedAsync(CancellationToken cancellationToken);

    /// <summary>The sites for the given facility ids. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, AuditSite>> GetSitesAsync(IReadOnlyCollection<Guid> facilityIds, CancellationToken cancellationToken);

    /// <summary>The fee of each of the given quotations. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, EngagementFee>> GetFeesAsync(IReadOnlyCollection<Guid> quotationIds, CancellationToken cancellationToken);

    /// <summary>The records behind the audit of one proforma. The caller decides which of them its reader may see. Null when they are gone.</summary>
    Task<AuditBackground?> GetBackgroundAsync(Guid proformaId, Guid facilityId, CancellationToken cancellationToken);

    /// <summary>The consultancy's own name, for messages. Null until the business details are filled in.</summary>
    Task<string?> GetTradingNameAsync(CancellationToken cancellationToken);
}
