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

/// <summary>What scheduling needs to know about clients: which audits are paid for, and where they are.</summary>
public interface ISchedulingFeed
{
    /// <summary>Every engagement that is cleared for scheduling, oldest first.</summary>
    Task<IReadOnlyList<ClearedEngagement>> ListClearedAsync(CancellationToken cancellationToken);

    /// <summary>The sites for the given facility ids. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, AuditSite>> GetSitesAsync(IReadOnlyCollection<Guid> facilityIds, CancellationToken cancellationToken);

    /// <summary>The consultancy's own name, for messages. Null until the business details are filled in.</summary>
    Task<string?> GetTradingNameAsync(CancellationToken cancellationToken);
}
