using Crm.Clients.Application.Facilities;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class FacilityEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var facilities = api.MapGroup("/facilities").WithTags("Facilities");

        facilities.MapGet("/", async (FacilityService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Enrollment.Read);

        facilities.MapGet("/{id:guid}", async (Guid id, FacilityService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Read);

        facilities.MapPost("/", async (FacilityRequest request, FacilityService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<FacilityRequest>()
            .RequirePermission(Permissions.Enrollment.Create);

        facilities.MapPut("/{id:guid}", async (Guid id, FacilityRequest request, FacilityService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<FacilityRequest>()
            .RequirePermission(Permissions.Enrollment.Update);

        facilities.MapDelete("/{id:guid}", async (Guid id, FacilityService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Delete);
    }
}
