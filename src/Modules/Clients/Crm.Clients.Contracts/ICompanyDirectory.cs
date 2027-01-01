namespace Crm.Clients.Contracts;

/// <param name="Name">The trade name, which is how people refer to the company.</param>
public sealed record CompanySummary(Guid Id, string Name, string? City);

/// <summary>The client companies, for modules that refer to a company by its id.</summary>
public interface ICompanyDirectory
{
    /// <summary>Every company, by name.</summary>
    Task<IReadOnlyList<CompanySummary>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Names for the given company ids. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
