namespace Crm.Identity.Contracts.Directory;

public sealed record UserSummary(Guid Id, string FullName);

/// <summary>What other modules may ask about users: names for display and who holds a role.</summary>
public interface IUserLookup
{
    /// <summary>Active users holding the role, by name. Used for owner pickers.</summary>
    Task<IReadOnlyList<UserSummary>> ListActiveInRoleAsync(string role, CancellationToken cancellationToken);

    /// <summary>Names for the given user ids. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>The role each of the given users holds today. Someone with several has them all, separated by commas.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetRolesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
