using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;

namespace Crm.Web.Common.Authorization;

/// <summary>The caller must hold the permission through at least one of their roles.</summary>
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

/// <summary>The caller must hold at least one of the permissions.</summary>
public sealed record AnyPermissionRequirement(IReadOnlyList<string> Permissions) : IAuthorizationRequirement;

/// <summary>
/// Builds a policy for any name of the form "permission:{name}", so permissions do not have
/// to be registered one by one.
/// </summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public const string PolicyPrefix = "permission:";

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(PolicyPrefix, StringComparison.Ordinal))
        {
            return await base.GetPolicyAsync(policyName);
        }

        return new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(policyName[PolicyPrefix.Length..]))
            .Build();
    }
}

public sealed class PermissionAuthorizationHandler(IPermissionService permissions, ICurrentUser currentUser)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (!currentUser.IsAuthenticated)
        {
            return;
        }

        var scope = await permissions.GetScopeAsync(currentUser.Roles, requirement.Permission);
        if (scope is not null)
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class AnyPermissionAuthorizationHandler(IPermissionService permissions, ICurrentUser currentUser)
    : AuthorizationHandler<AnyPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, AnyPermissionRequirement requirement)
    {
        if (!currentUser.IsAuthenticated)
        {
            return;
        }

        foreach (var permission in requirement.Permissions)
        {
            if (await permissions.GetScopeAsync(currentUser.Roles, permission) is not null)
            {
                context.Succeed(requirement);
                return;
            }
        }
    }
}

public static class PermissionEndpointExtensions
{
    /// <summary>
    /// Requires the permission to call the endpoint. A permission held with scope "Own" also
    /// passes here; the handler must then check that the record belongs to the caller.
    /// </summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(PermissionPolicyProvider.PolicyPrefix + permission);
}
