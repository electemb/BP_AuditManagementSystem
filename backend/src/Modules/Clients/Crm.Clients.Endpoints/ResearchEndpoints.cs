using Crm.Clients.Application.Research;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class ResearchEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var research = api.MapGroup("/research").WithTags("Client research");

        // Sales sees the list with results only; the service leaves the findings out for them.
        research.MapGet("/", async (ResearchService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequireAuthorization(policy => policy.RequireAuthenticatedUser().AddRequirements(
                new AnyPermissionRequirement([Permissions.Research.Read, Permissions.Research.ReadResult])));

        research.MapGet("/{id:guid}", async (Guid id, ResearchService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Research.Read);

        api.MapPost("/enrollments/{enrollmentId:guid}/research", async (Guid enrollmentId, ResearchService service, CancellationToken ct) =>
                (await service.StartAsync(enrollmentId, ct)).ToHttp())
            .WithTags("Client research")
            .RequirePermission(Permissions.Research.Create)
            .WithSummary("Start the research on a submitted enrollment.");

        research.MapPut("/{id:guid}/checks/{category}", async (Guid id, string category, HttpRequest http, ResearchService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Uploads.NotMultipart();
                }

                var form = await http.ReadFormAsync(ct);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                var upload = new CheckUpload(
                    form["source"], Uploads.ReadDate(form["checkedOn"]), form["severity"], form["finding"],
                    file is null || content is null ? null : Uploads.ToUpload(file, content));
                return (await service.RecordCheckAsync(id, category, upload, ct)).ToHttp();
            })
            .RequirePermission(Permissions.Research.Update)
            .WithSummary("Record one check as multipart form data: source, checkedOn, severity, finding and an optional file.");

        research.MapGet("/{id:guid}/checks/{category}/file", async (Guid id, string category, ResearchService service, CancellationToken ct) =>
            {
                var result = await service.OpenCheckFileAsync(id, category, ct);
                return result.IsFailure
                    ? result.Error.ToProblem()
                    : Results.File(result.Value.Content, result.Value.Info.ContentType, result.Value.Info.FileName);
            })
            .RequirePermission(Permissions.Research.Read);

        // Operations decides open research, a Reviewer decides research with a high finding. The service tells them apart.
        research.MapPost("/{id:guid}/decision", async (Guid id, ResearchDecisionRequest request, ResearchService service, CancellationToken ct) =>
                (await service.DecideAsync(id, request, ct)).ToHttp())
            .Validate<ResearchDecisionRequest>()
            .RequireAuthorization(policy => policy.RequireAuthenticatedUser().AddRequirements(
                new AnyPermissionRequirement([Permissions.Research.Update, Permissions.Research.Approve])));

        research.MapPost("/{id:guid}/return", async (Guid id, ReasonRequest request, ResearchService service, CancellationToken ct) =>
                (await service.ReturnAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Research.Approve)
            .WithSummary("Send research that is waiting for approval back to Operations.");
    }
}
