using Crm.Identity.Infrastructure.Persistence;
using Crm.SharedKernel.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Crm.Identity.Infrastructure.Security;

/// <summary>
/// Resolves permissions from the role matrix in the database. Permissions are not put in the
/// access token, so a change to a role applies within <see cref="CacheFor"/> without anyone
/// signing in again.
/// </summary>
internal sealed class PermissionService(CrmIdentityDbContext db, IMemoryCache cache) : IPermissionService
{
    internal const string CacheKey = "identity:permission-matrix";
    internal static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(2);

    private static readonly IReadOnlyDictionary<string, PermissionScope> None =
        new Dictionary<string, PermissionScope>();

    public async ValueTask<PermissionScope?> GetScopeAsync(
        IReadOnlyCollection<string> roles, string permission, CancellationToken cancellationToken = default)
    {
        var matrix = await GetMatrixAsync(cancellationToken);
        PermissionScope? widest = null;
        foreach (var role in roles)
        {
            if (matrix.TryGetValue(role, out var granted)
                && granted.TryGetValue(permission, out var scope)
                && (widest is null || scope > widest))
            {
                widest = scope;
            }
        }

        return widest;
    }

    public async ValueTask<IReadOnlyDictionary<string, PermissionScope>> GetPermissionsAsync(
        IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default)
    {
        var matrix = await GetMatrixAsync(cancellationToken);
        var combined = new SortedDictionary<string, PermissionScope>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            foreach (var (permission, scope) in matrix.GetValueOrDefault(role, None))
            {
                if (!combined.TryGetValue(permission, out var existing) || scope > existing)
                {
                    combined[permission] = scope;
                }
            }
        }

        return combined;
    }

    private async ValueTask<Dictionary<string, IReadOnlyDictionary<string, PermissionScope>>> GetMatrixAsync(
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out Dictionary<string, IReadOnlyDictionary<string, PermissionScope>>? matrix)
            && matrix is not null)
        {
            return matrix;
        }

        var rows = await db.Roles.AsNoTracking()
            .Select(r => new { r.Name, Permissions = r.Permissions.Select(p => new { p.Permission, p.Scope }).ToList() })
            .ToListAsync(cancellationToken);

        matrix = rows.ToDictionary(
            r => r.Name!,
            r => (IReadOnlyDictionary<string, PermissionScope>)r.Permissions.ToDictionary(p => p.Permission, p => p.Scope),
            StringComparer.OrdinalIgnoreCase);

        cache.Set(CacheKey, matrix, CacheFor);
        return matrix;
    }
}
