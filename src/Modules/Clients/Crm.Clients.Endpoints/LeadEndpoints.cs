using Crm.Clients.Application.Leads;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class LeadEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var leads = api.MapGroup("/leads").WithTags("Leads");

        leads.MapGet("/", async (LeadService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Leads.Read);

        leads.MapGet("/{id:guid}", async (Guid id, LeadService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Leads.Read);

        leads.MapPost("/", async (LeadRequest request, LeadService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<LeadRequest>()
            .RequirePermission(Permissions.Leads.Create);

        leads.MapPut("/{id:guid}", async (Guid id, LeadRequest request, LeadService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<LeadRequest>()
            .RequirePermission(Permissions.Leads.Update);

        leads.MapDelete("/{id:guid}", async (Guid id, LeadService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Leads.Update)
            .WithSummary("Delete a lead and its activity. This cannot be undone.");

        leads.MapPost("/{id:guid}/activities", async (Guid id, LogActivityRequest request, LeadService service, CancellationToken ct) =>
                (await service.LogActivityAsync(id, request, ct)).ToHttp())
            .Validate<LogActivityRequest>()
            .RequirePermission(Permissions.Leads.Update)
            .WithSummary("Log a call, meeting or note, optionally moving the stage and the next follow-up.");

        leads.MapPost("/{id:guid}/stage", async (Guid id, MoveLeadRequest request, LeadService service, CancellationToken ct) =>
                (await service.MoveAsync(id, request, ct)).ToHttp())
            .Validate<MoveLeadRequest>()
            .RequirePermission(Permissions.Leads.Update);

        leads.MapPut("/{id:guid}/follow-up", async (Guid id, SetFollowUpRequest request, LeadService service, CancellationToken ct) =>
                (await service.SetFollowUpAsync(id, request, ct)).ToHttp())
            .RequirePermission(Permissions.Leads.Update);

        leads.MapPost("/assign", async (AssignLeadsRequest request, LeadService service, CancellationToken ct) =>
                (await service.AssignAsync(request, ct)).ToHttp())
            .Validate<AssignLeadsRequest>()
            .RequirePermission(Permissions.Leads.Update);

        leads.MapPost("/{id:guid}/reveal", async (Guid id, RevealRequest request, LeadService service, CancellationToken ct) =>
                (await service.RevealAsync(id, request, ct)).ToHttp())
            .Validate<RevealRequest>()
            .RequirePermission(Permissions.Enrollment.ViewUnmasked)
            .WithSummary("Show the phone or email in full. The reason is written to the audit log.");
    }
}
