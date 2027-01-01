namespace Crm.SharedKernel.Security;

/// <summary>How far a granted permission reaches.</summary>
public enum PermissionScope
{
    /// <summary>Only records assigned to or owned by the user ("own" in SRS section 2.4).</summary>
    Own = 1,

    /// <summary>Every record in the module.</summary>
    All = 2,
}

/// <summary>
/// Answers "may these roles do this?". Modules call it for endpoint checks and, with the
/// returned scope, for ownership checks on a single record.
/// </summary>
public interface IPermissionService
{
    /// <summary>The widest scope any of the roles holds for the permission, or null when none grants it.</summary>
    ValueTask<PermissionScope?> GetScopeAsync(
        IReadOnlyCollection<string> roles, string permission, CancellationToken cancellationToken = default);

    /// <summary>Every permission the roles hold, with the widest scope for each.</summary>
    ValueTask<IReadOnlyDictionary<string, PermissionScope>> GetPermissionsAsync(
        IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
}
