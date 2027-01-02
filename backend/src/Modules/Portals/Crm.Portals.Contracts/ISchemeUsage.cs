namespace Crm.Portals.Contracts;

/// <summary>How much a scheme is used. Answered by the module that keeps the audits.</summary>
public interface ISchemeUsage
{
    /// <summary>The number of audits of each scheme, by its code. A scheme without audits is left out.</summary>
    Task<IReadOnlyDictionary<string, int>> CountAuditsAsync(CancellationToken cancellationToken);
}
