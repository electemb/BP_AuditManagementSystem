using Crm.Identity.Contracts;
using Crm.Portals.Application;
using Crm.Portals.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Portals.Endpoints;

public static class PortalsEndpoints
{
    /// <summary>Maps the set-up of the audit schemes under the given versioned API group.</summary>
    public static IEndpointRouteBuilder MapPortalsEndpoints(this IEndpointRouteBuilder api)
    {
        var schemes = api.MapGroup("/schemes").WithTags("Schemes");
        schemes.MapGet("/", async (SchemeService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Schemes.Read);

        schemes.MapPost("/", async (SchemeRequest request, SchemeService service, CancellationToken ct) => (await service.AddAsync(request, ct)).ToHttp())
            .Validate<SchemeRequest>()
            .RequirePermission(Permissions.Schemes.Manage);

        schemes.MapPut("/{id:guid}", async (Guid id, SchemeRequest request, SchemeService service, CancellationToken ct) => (await service.ChangeAsync(id, request, ct)).ToHttp())
            .Validate<SchemeRequest>()
            .RequirePermission(Permissions.Schemes.Manage)
            .WithSummary("Change a scheme. Audits already on the portal keep the stages they started with.");
        return api;
    }
}
