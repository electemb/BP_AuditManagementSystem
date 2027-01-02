using Crm.Identity.Application.Administration;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Admin;
using Crm.SharedKernel.Security;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Identity.Endpoints;

/// <summary>User, role and sign-in policy administration. Every endpoint names the permission it needs.</summary>
internal static class AdminEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var admin = api.MapGroup("/admin").WithTags("Administration");

        admin.MapGet("/users", async (string? search, int? page, int? pageSize, UserAdminService users, CancellationToken ct) =>
                Results.Ok(await users.ListAsync(search, page ?? 1, pageSize ?? 25, ct)))
            .RequirePermission(Permissions.Administration.ReadUsers);

        admin.MapPost("/users", async (InviteUserRequest request, UserAdminService users, ICurrentUser actor, CancellationToken ct) =>
                (await users.InviteAsync(request, actor.UserId!.Value, ct)).ToHttp())
            .Validate<InviteUserRequest>()
            .RequirePermission(Permissions.Administration.ManageUsers)
            .WithSummary("Invite a user. They receive a link to set their password.");

        admin.MapPost("/users/{userId:guid}/resend-invitation", async (Guid userId, UserAdminService users, CancellationToken ct) =>
                (await users.ResendInvitationAsync(userId, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageUsers);

        admin.MapPut("/users/{userId:guid}/roles", async (Guid userId, SetUserRolesRequest request, UserAdminService users, ICurrentUser actor, CancellationToken ct) =>
                (await users.SetRolesAsync(userId, request, actor.UserId!.Value, ct)).ToHttp())
            .Validate<SetUserRolesRequest>()
            .RequirePermission(Permissions.Administration.ManageUsers);

        admin.MapPost("/users/{userId:guid}/suspend", async (Guid userId, UserAdminService users, ICurrentUser actor, CancellationToken ct) =>
                (await users.SuspendAsync(userId, actor.UserId!.Value, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageUsers);

        admin.MapPost("/users/{userId:guid}/reinstate", async (Guid userId, UserAdminService users, ICurrentUser actor, CancellationToken ct) =>
                (await users.ReinstateAsync(userId, actor.UserId!.Value, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageUsers);

        admin.MapPost("/users/{userId:guid}/deactivate", async (Guid userId, UserAdminService users, ICurrentUser actor, CancellationToken ct) =>
                (await users.DeactivateAsync(userId, actor.UserId!.Value, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageUsers)
            .WithSummary("End the engagement. Access stops at once; history is kept.");

        admin.MapPost("/users/{userId:guid}/reset-mfa", async (Guid userId, UserAdminService users, ICurrentUser actor, CancellationToken ct) =>
                (await users.ResetMfaAsync(userId, actor.UserId!.Value, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageUsers)
            .WithSummary("Remove a lost authenticator so the user can set up a new one.");

        admin.MapGet("/roles", async (SecurityAdminService security, CancellationToken ct) =>
                Results.Ok(await security.ListRolesAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadRoles);

        admin.MapGet("/security-policy", async (SecurityAdminService security, CancellationToken ct) =>
                Results.Ok(await security.GetPolicyAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadSettings);

        admin.MapPut("/security-policy", async (UpdateSecurityPolicyRequest request, SecurityAdminService security, ICurrentUser actor, CancellationToken ct) =>
                (await security.UpdatePolicyAsync(request, actor.UserId!.Value, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageSettings)
            .WithSummary("Change the remember-device period and session timeouts.");
    }
}
