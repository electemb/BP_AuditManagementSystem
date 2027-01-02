using Crm.Clients.Application.Privacy;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class PrivacyEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var consents = api.MapGroup("/consents").WithTags("Personal data").RequirePermission(Permissions.Administration.ManageDataRequests);
        consents.MapGet("/", async (PrivacyService service, CancellationToken ct) => (await service.ListConsentsAsync(ct)).ToHttp())
            .WithSummary("Who agreed to what, when and how.");

        consents.MapPost("/{id:guid}/withdraw", async (Guid id, ReasonRequest request, PrivacyService service, CancellationToken ct) =>
                (await service.WithdrawAsync(id, request.Reason, ct)).ToHttp())
            .Validate<ReasonRequest>();

        consents.MapPost("/{id:guid}/link", async (Guid id, PrivacyService service, CancellationToken ct) => (await service.CreateLinkAsync(id, ct)).ToHttp())
            .WithSummary("Create a link for the person who gave this consent. The token is returned only here.");

        var requests = api.MapGroup("/data-requests").WithTags("Personal data").RequirePermission(Permissions.Administration.ManageDataRequests);
        requests.MapGet("/", async (PrivacyService service, CancellationToken ct) => (await service.ListRequestsAsync(ct)).ToHttp());

        requests.MapPost("/", async (DataRequestRequest request, PrivacyService service, CancellationToken ct) => (await service.RecordAsync(request, ct)).ToHttp())
            .Validate<DataRequestRequest>();

        requests.MapPost("/{id:guid}/complete", async (Guid id, CompleteDataRequestRequest request, PrivacyService service, CancellationToken ct) =>
                (await service.CompleteAsync(id, request, ct)).ToHttp())
            .Validate<CompleteDataRequestRequest>();

        // A POST, because every export is written to the audit log.
        requests.MapPost("/{id:guid}/export", async (Guid id, PrivacyService service, CancellationToken ct) => (await service.ExportAsync(id, ct)).ToHttp());

        // Reached by a person with no account. The link's secret is the only thing that lets them in.
        var link = api.MapGroup("/public/consent-links/{token}").WithTags("Client links").AllowAnonymous().RequireRateLimiting(RateLimitPolicies.PublicForms);
        link.MapGet("/", async (string token, PrivacyService service, CancellationToken ct) => (await service.OpenLinkAsync(token, ct)).ToHttp());

        link.MapPost("/consents/{id:guid}/withdraw", async (string token, Guid id, PrivacyService service, CancellationToken ct) =>
            (await service.WithdrawByLinkAsync(token, id, ct)).ToHttp());

        link.MapPost("/data-requests", async (string token, ClientDataRequest request, PrivacyService service, CancellationToken ct) =>
                (await service.RequestByLinkAsync(token, request, ct)).ToHttp())
            .Validate<ClientDataRequest>();
    }
}
