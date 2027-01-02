using Crm.Identity.Application.Abstractions;
using Crm.Identity.Contracts.Admin;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Policies;
using Crm.SharedKernel.Results;

namespace Crm.Identity.Application.Administration;

/// <summary>Reads roles and reads or changes the sign-in policy.</summary>
public sealed class SecurityAdminService(
    ISecurityPolicyRepository policies,
    IRoleRepository roles,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<RoleResponse>> ListRolesAsync(CancellationToken cancellationToken)
    {
        var all = await roles.ListAsync(cancellationToken);
        return
        [
            .. all.Select(r => new RoleResponse(
                r.Id,
                r.Name!,
                r.Description,
                r.AssignableTo.ToString(),
                r.RequiresMfa,
                r.IsSystem,
                [.. r.Permissions.OrderBy(p => p.Permission, StringComparer.Ordinal)
                    .Select(p => new RolePermissionResponse(p.Permission, p.Scope.ToString()))])),
        ];
    }

    public async Task<SecurityPolicyResponse> GetPolicyAsync(CancellationToken cancellationToken) =>
        ToResponse(await policies.GetAsync(cancellationToken));

    public async Task<Result<SecurityPolicyResponse>> UpdatePolicyAsync(
        UpdateSecurityPolicyRequest request, Guid actorId, CancellationToken cancellationToken)
    {
        var policy = await policies.GetAsync(cancellationToken);
        var updated = policy.Update(
            request.MfaRememberDeviceDays,
            request.SessionIdleTimeoutMinutes,
            request.SessionLifetimeHours,
            actorId,
            clock.GetUtcNow());

        if (updated.IsFailure)
        {
            return updated.Error;
        }

        events.Record(
            SecurityEventType.SecurityPolicyChanged,
            userId: null,
            actorId: actorId,
            detail: $"remember device {policy.MfaRememberDeviceDays} days, idle {policy.SessionIdleTimeoutMinutes} min, "
                + $"lifetime {policy.SessionLifetimeHours} h");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToResponse(policy);
    }

    private static SecurityPolicyResponse ToResponse(SecurityPolicy policy) => new(
        policy.MfaRememberDeviceDays,
        policy.SessionIdleTimeoutMinutes,
        policy.SessionLifetimeHours,
        SecurityPolicy.MaxRememberDeviceDays,
        policy.UpdatedAt);
}
