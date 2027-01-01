using Crm.Identity.Contracts;
using Crm.Scheduling.Application;
using Crm.Scheduling.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Scheduling.Endpoints;

public static class SchedulingEndpoints
{
    /// <summary>
    /// Maps allocation, offers and the allocation settings under the given versioned API group, for example /api/v1.
    /// A permission held for one's own audits only passes the endpoint check, so the services decide.
    /// </summary>
    public static IEndpointRouteBuilder MapSchedulingEndpoints(this IEndpointRouteBuilder api)
    {
        MapAllocation(api.MapGroup("/allocation").WithTags("Allocation"));
        MapOffers(api.MapGroup("/offers").WithTags("Offers"));
        MapSettings(api.MapGroup("/allocation-settings").WithTags("Allocation"));
        MapMyWork(api.MapGroup("/my-work").WithTags("My work"));
        return api;
    }

    private static void MapAllocation(RouteGroupBuilder allocation)
    {
        allocation.MapGet("/", async (AllocationService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Offers.Read)
            .WithSummary("Audits that are paid for and still need an auditor.");

        allocation.MapGet("/{auditId:guid}", async (Guid auditId, AllocationService service, CancellationToken ct) =>
                (await service.GetAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Offers.Read)
            .WithSummary("One audit with its dates, as the reader may see them, and every auditor checked against it.");

        allocation.MapPut("/{auditId:guid}/dates", async (Guid auditId, SetDatesRequest request, AllocationService service, CancellationToken ct) =>
                (await service.SetDatesAsync(auditId, request, ct)).ToHttp())
            .Validate<SetDatesRequest>()
            .RequirePermission(Permissions.Scheduling.Update);

        allocation.MapPost("/{auditId:guid}/offers", async (Guid auditId, SendOfferRequest request, AllocationService service, CancellationToken ct) =>
                (await service.SendOfferAsync(auditId, request, ct)).ToHttp())
            .Validate<SendOfferRequest>()
            .RequirePermission(Permissions.Offers.Create);

    }

    private static void MapOffers(RouteGroupBuilder offers)
    {
        offers.MapGet("/", async (OfferService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Offers.Read);

        offers.MapPost("/{id:guid}/remind", async (Guid id, OfferService service, CancellationToken ct) => (await service.RemindAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Offers.Update);

        offers.MapPost("/{id:guid}/withdraw", async (Guid id, OfferService service, CancellationToken ct) => (await service.WithdrawAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Offers.Update);

        offers.MapPost("/{id:guid}/remove-auditor", async (Guid id, ReasonRequest request, OfferService service, CancellationToken ct) =>
                (await service.RemoveAuditorAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Offers.Update)
            .WithSummary("Take the audit back from the auditor who accepted, so another can be chosen.");
    }

    /// <summary>What a signed-in auditor has been offered and has booked. The service finds the auditor behind the user.</summary>
    private static void MapMyWork(RouteGroupBuilder work)
    {
        work.MapGet("/", async (MyWorkService service, CancellationToken ct) => (await service.GetAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Offers.Read);

        work.MapPost("/offers/{id:guid}/accept", async (Guid id, MyAcceptRequest request, MyWorkService service, CancellationToken ct) =>
                (await service.AcceptAsync(id, request, ct)).ToHttp())
            .Validate<MyAcceptRequest>()
            .RequirePermission(Permissions.Offers.Respond);

        work.MapPost("/offers/{id:guid}/decline", async (Guid id, MyDeclineRequest request, MyWorkService service, CancellationToken ct) =>
                (await service.DeclineAsync(id, request, ct)).ToHttp())
            .Validate<MyDeclineRequest>()
            .RequirePermission(Permissions.Offers.Respond);
    }

    private static void MapSettings(RouteGroupBuilder settings)
    {
        settings.MapGet("/", async (AllocationSettingsService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadSettings);

        settings.MapPut("/", async (AllocationSettingsRequest request, AllocationSettingsService service, CancellationToken ct) =>
                (await service.UpdateAsync(request, ct)).ToHttp())
            .Validate<AllocationSettingsRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);
    }
}
