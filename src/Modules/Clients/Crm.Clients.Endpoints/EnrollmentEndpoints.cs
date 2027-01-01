using System.Text.Json;
using Crm.Clients.Application.Companies;
using Crm.Clients.Application.Enrollments;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Enrollments;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Results;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Crm.Clients.Endpoints;

internal static class EnrollmentEndpoints
{
    /// <summary>Several scanned documents travel with one application.</summary>
    private const long MaxApplicationBytes = 64L * 1024 * 1024;
    private const string PayloadPart = "payload";

    public static void Map(IEndpointRouteBuilder api)
    {
        var enrollments = api.MapGroup("/enrollments").WithTags("Enrollments");

        enrollments.MapGet("/", async (Guid? companyId, EnrollmentService service, CancellationToken ct) =>
                Results.Ok(await service.ListAsync(companyId, ct)))
            .RequirePermission(Permissions.Enrollment.Read);

        enrollments.MapGet("/{id:guid}", async (Guid id, EnrollmentService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Read);

        enrollments.MapPost("/", async (HttpContext http, EnrollmentApplicationService service, IOptions<JsonOptions> json, CancellationToken ct) =>
                await WithApplicationAsync<EnrollmentApplicationRequest>(http, json.Value, async (request, files) =>
                    (await service.CreateAsync(request, files, Uploads.OriginOf(http), ct)).ToHttp(), ct))
            .RequirePermission(Permissions.Enrollment.Create)
            .WithMetadata(new RequestSizeLimitAttribute(MaxApplicationBytes))
            .WithSummary("Create an enrollment as multipart form data: a JSON part named payload, and one file part per document row.");

        enrollments.MapPut("/{id:guid}", async (Guid id, EnrollmentUpdateRequest request, EnrollmentService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<EnrollmentUpdateRequest>()
            .RequirePermission(Permissions.Enrollment.Update);

        enrollments.MapPost("/{id:guid}/submit", async (Guid id, EnrollmentService service, CancellationToken ct) =>
                (await service.SubmitAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Update);

        enrollments.MapPost("/{id:guid}/hold", async (Guid id, ReasonRequest request, EnrollmentService service, CancellationToken ct) =>
                (await service.PutOnHoldAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Enrollment.Update);

        enrollments.MapPost("/{id:guid}/resume", async (Guid id, EnrollmentService service, CancellationToken ct) =>
                (await service.ResumeAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Update);

        enrollments.MapDelete("/{id:guid}", async (Guid id, EnrollmentService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Delete)
            .WithSummary("Delete an enrollment that research has not started on.");

        api.MapPost("/enrollment-links", async (CreateEnrollmentLinkRequest request, EnrollmentLinkService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .WithTags("Enrollments")
            .Validate<CreateEnrollmentLinkRequest>()
            .RequirePermission(Permissions.Enrollment.Create)
            .WithSummary("Create a link a client can use once to send their own enrollment. The token is returned only here.");

        MapClientForm(api.MapGroup("/public/enrollment-links/{token}").WithTags("Client links"));
    }

    /// <summary>Reached by a client with no account. The link's secret is the only thing that lets them in.</summary>
    private static void MapClientForm(RouteGroupBuilder form)
    {
        form.MapGet("/", async (string token, EnrollmentLinkService service, CancellationToken ct) =>
                (await service.GetFormAsync(token, ct)).ToHttp())
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicForms);

        form.MapPost("/", async (string token, HttpContext http, EnrollmentLinkService service, IOptions<JsonOptions> json, CancellationToken ct) =>
                await WithApplicationAsync<ClientApplicationRequest>(http, json.Value, async (request, files) =>
                    (await service.SubmitAsync(token, request, files, Uploads.OriginOf(http), ct)).ToHttp(), ct))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicForms)
            .WithMetadata(new RequestSizeLimitAttribute(MaxApplicationBytes));
    }

    /// <summary>Reads the JSON part and the files, runs the handler, and closes the file streams afterwards.</summary>
    private static async Task<IResult> WithApplicationAsync<TRequest>(
        HttpContext http,
        JsonOptions json,
        Func<TRequest, IReadOnlyDictionary<string, KycUploadFile>, Task<IResult>> handle,
        CancellationToken ct)
        where TRequest : class
    {
        if (!http.Request.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.Request.ReadFormAsync(ct);
        TRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<TRequest>(form[PayloadPart].ToString(), json.SerializerOptions);
        }
        catch (JsonException)
        {
            request = null;
        }

        if (request is null)
        {
            return Error.Validation("request.missing_body", "The application details are missing or cannot be read.").ToProblem();
        }

        List<Stream> streams = [];
        try
        {
            Dictionary<string, KycUploadFile> files = new(StringComparer.Ordinal);
            foreach (var file in form.Files)
            {
                var content = file.OpenReadStream();
                streams.Add(content);
                files[file.Name] = Uploads.ToUpload(file, content);
            }

            return await handle(request, files);
        }
        finally
        {
            foreach (var stream in streams)
            {
                await stream.DisposeAsync();
            }
        }
    }
}
