using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Domain.Roles;

/// <summary>
/// A named set of permissions. The permission matrix is data, so an administrator can change
/// what a role may do without a release.
/// </summary>
public sealed class Role : IdentityRole<Guid>
{
    public const int DescriptionMaxLength = 300;

    private readonly List<RolePermission> _permissions = [];

    private Role()
    {
    }

    public string Description { get; private set; } = string.Empty;

    /// <summary>The kind of account that may hold this role.</summary>
    public UserType AssignableTo { get; private set; }

    /// <summary>Holders must sign in with two-factor authentication (NFR-SEC-02).</summary>
    public bool RequiresMfa { get; private set; }

    /// <summary>Seeded by the system; cannot be deleted or renamed.</summary>
    public bool IsSystem { get; private set; }

    public IReadOnlyCollection<RolePermission> Permissions => _permissions;

    public static Role Create(string name, string description, UserType assignableTo, bool requiresMfa, bool isSystem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Role
        {
            Id = Guid.CreateVersion7(),
            Name = name.Trim(),
            Description = description.Trim(),
            AssignableTo = assignableTo,
            RequiresMfa = requiresMfa,
            IsSystem = isSystem,
        };
    }

    public void RequireMfa(bool required) => RequiresMfa = required;

    /// <summary>Grants the permission, or changes its scope when already granted.</summary>
    public void Grant(string permission, PermissionScope scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);

        var existing = _permissions.Find(p => p.Permission == permission);
        if (existing is null)
        {
            _permissions.Add(new RolePermission(Id, permission, scope));
        }
        else
        {
            existing.ChangeScope(scope);
        }
    }

    public void Revoke(string permission) => _permissions.RemoveAll(p => p.Permission == permission);
}

public sealed class RolePermission
{
    public const int PermissionMaxLength = 100;

    private RolePermission()
    {
    }

    internal RolePermission(Guid roleId, string permission, PermissionScope scope)
    {
        RoleId = roleId;
        Permission = permission;
        Scope = scope;
    }

    public Guid RoleId { get; private set; }

    public string Permission { get; private set; } = string.Empty;

    public PermissionScope Scope { get; private set; }

    internal void ChangeScope(PermissionScope scope) => Scope = scope;
}
