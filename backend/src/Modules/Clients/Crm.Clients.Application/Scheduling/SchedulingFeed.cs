using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;

namespace Crm.Clients.Application.Scheduling;

/// <summary>What the scheduling module may ask about paid engagements and their sites.</summary>
internal sealed class SchedulingFeed(
    IBillingRepository billing,
    IQuotationRepository quotations,
    IEnrollmentRepository enrollments,
    IFacilityRepository facilities,
    ICompanyRepository companies,
    ICommercialRepository commercial) : ISchedulingFeed
{
    public async Task<IReadOnlyList<ClearedEngagement>> ListClearedAsync(CancellationToken cancellationToken)
    {
        var cleared = (await billing.ListAsync(cancellationToken)).Where(p => p.Clearance is not null).OrderBy(p => p.CreatedAt).ToList();
        if (cleared.Count == 0)
        {
            return [];
        }

        var quoted = (await quotations.FindManyAsync([.. cleared.Select(p => p.QuotationId)], cancellationToken)).ToDictionary(q => q.Id);
        var enrolled = (await enrollments.FindManyAsync([.. quoted.Values.Select(q => q.EnrollmentId)], cancellationToken)).ToDictionary(e => e.Id);

        var result = new List<ClearedEngagement>(cleared.Count);
        foreach (var proforma in cleared)
        {
            if (!quoted.TryGetValue(proforma.QuotationId, out var quotation) || !enrolled.TryGetValue(quotation.EnrollmentId, out var enrollment))
            {
                continue;
            }

            result.Add(new ClearedEngagement(
                proforma.Id, proforma.AgreementId, quotation.Id, enrollment.Id, quotation.CompanyId, enrollment.PayingCompanyId,
                quotation.FacilityId, quotation.SchemeCode, Math.Max(1, (int)Math.Ceiling(quotation.ManDays))));
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, AuditSite>> GetSitesAsync(IReadOnlyCollection<Guid> facilityIds, CancellationToken cancellationToken)
    {
        if (facilityIds.Count == 0)
        {
            return new Dictionary<Guid, AuditSite>();
        }

        var wanted = facilityIds.ToHashSet();
        var sites = (await facilities.ListAsync(null, cancellationToken)).Where(f => wanted.Contains(f.Id)).ToList();
        var owners = (await companies.ListAsync(cancellationToken)).ToDictionary(c => c.Id);

        return sites.Where(f => owners.ContainsKey(f.CompanyId)).ToDictionary(f => f.Id, f =>
        {
            var company = owners[f.CompanyId];
            var address = string.Join(", ", new[] { f.Address, f.City, f.PostalCode }.Where(part => !string.IsNullOrWhiteSpace(part)));
            return new AuditSite(
                f.Id, f.Name, f.City ?? company.City, address.Length > 0 ? address : null, f.Latitude, f.Longitude, company.Id, company.TradeName, company.LegalName,
                company.Country, company.State, [.. f.Blackouts.Select(b => new ClosedPeriod(b.StartsOn, b.EndsOn, b.Reason))]);
        });
    }

    public async Task<string?> GetTradingNameAsync(CancellationToken cancellationToken) =>
        (await commercial.FindProfileAsync(cancellationToken))?.TradingName is { Length: > 0 } name ? name : null;
}
