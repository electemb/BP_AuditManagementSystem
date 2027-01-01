namespace Crm.Identity.Contracts.Admin;

public sealed record UserSummaryResponse(
    Guid Id,
    string Email,
    string FullName,
    string UserType,
    string Status,
    IReadOnlyList<string> Roles,
    bool MfaEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastSignInAt);

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

/// <param name="UserType">Employee, Auditor or Customer.</param>
public sealed record InviteUserRequest(string Email, string FullName, string UserType, IReadOnlyList<string> Roles);

public sealed record SetUserRolesRequest(IReadOnlyList<string> Roles);

public sealed record RoleResponse(
    Guid Id,
    string Name,
    string Description,
    string AssignableTo,
    bool RequiresMfa,
    bool IsSystem,
    IReadOnlyList<RolePermissionResponse> Permissions);

public sealed record RolePermissionResponse(string Permission, string Scope);

public sealed record SecurityPolicyResponse(
    int MfaRememberDeviceDays,
    int SessionIdleTimeoutMinutes,
    int SessionLifetimeHours,
    int MaxRememberDeviceDays,
    DateTimeOffset UpdatedAt);

public sealed record UpdateSecurityPolicyRequest(
    int MfaRememberDeviceDays, int SessionIdleTimeoutMinutes, int SessionLifetimeHours);
