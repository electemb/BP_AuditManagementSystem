using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;

namespace Crm.Clients.Application.Companies;

/// <summary>What other modules may ask about client companies.</summary>
internal sealed class CompanyDirectory(ICompanyRepository companies) : ICompanyDirectory
{
    public async Task<IReadOnlyList<CompanySummary>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await companies.ListAsync(cancellationToken)).Select(c => new CompanySummary(c.Id, c.TradeName, c.City))];

    public Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        companies.GetTradeNamesAsync(ids, cancellationToken);
}
