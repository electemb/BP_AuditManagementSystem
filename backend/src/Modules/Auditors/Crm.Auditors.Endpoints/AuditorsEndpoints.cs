using System.Globalization;
using System.Text.Json;
using Crm.Auditors.Application;
using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Crm.Auditors.Endpoints;

public static class AuditorsEndpoints
{
    /// <summary>Several certificates travel with one auditor.</summary>
    private const long MaxRequestBytes = 64L * 1024 * 1024;
    private const string PayloadPart = "payload";

    /// <summary>
    /// Maps the auditor pool and audit firms under the given versioned API group, for example /api/v1.
    /// A permission held for one's own record only passes the endpoint check, so the services decide.
    /// </summary>
    public static IEndpointRouteBuilder MapAuditorsEndpoints(this IEndpointRouteBuilder api)
    {
        MapAuditors(api.MapGroup("/auditors").WithTags("Auditors"));
        MapCv(api.MapGroup("/auditors/{id:guid}").WithTags("Auditors"));
        MapFirms(api.MapGroup("/audit-firms").WithTags("Audit firms"));
        MapConduct(api.MapGroup("/code-of-conduct").WithTags("Code of conduct"));
        return api;
    }

    private static void MapAuditors(RouteGroupBuilder auditors)
    {
        auditors.MapGet("/", async (AuditorService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.AuditorPool.Read);

        auditors.MapGet("/options", async (AuditorService service, CancellationToken ct) => Results.Ok(await service.OptionsAsync(ct)))
            .RequirePermission(Permissions.AuditorPool.Read);

        auditors.MapGet("/me", async (MyProfileService service, CancellationToken ct) => (await service.GetAsync(ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Read);

        auditors.MapPut("/me/contact", async (MyContactRequest request, MyProfileService service, CancellationToken ct) =>
                (await service.ChangeContactAsync(request, ct)).ToHttp())
            .Validate<MyContactRequest>()
            .RequirePermission(Permissions.AuditorPool.Update);

        auditors.MapPost("/me/conflicts", async (MyConflictRequest request, MyProfileService service, CancellationToken ct) =>
                (await service.DeclareConflictAsync(request, ct)).ToHttp())
            .Validate<MyConflictRequest>()
            .RequirePermission(Permissions.AuditorPool.Update);

        auditors.MapGet("/{id:guid}", async (Guid id, AuditorService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Read);

        auditors.MapPost("/", (HttpContext http, IOptions<JsonOptions> json, AuditorService service, CancellationToken ct) =>
                WithFormAsync(http, json.Value, async (request, files) => (await service.CreateAsync(request, files, ct)).ToHttp(), ct))
            .RequirePermission(Permissions.AuditorPool.Create)
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithSummary("Add an auditor as multipart form data: a JSON part named payload, a file part per qualification proof, and idFile.");

        auditors.MapPut("/{id:guid}", (Guid id, HttpContext http, IOptions<JsonOptions> json, AuditorService service, CancellationToken ct) =>
                WithFormAsync(http, json.Value, async (request, files) => (await service.UpdateAsync(id, request, files, ct)).ToHttp(), ct))
            .RequirePermission(Permissions.AuditorPool.Update)
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        auditors.MapPost("/{id:guid}/end", async (Guid id, ReasonRequest request, AuditorService service, CancellationToken ct) =>
                (await service.EndAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.AuditorPool.Update);

        auditors.MapPost("/{id:guid}/onboarding/{step}", async (Guid id, string step, AuditorService service, CancellationToken ct) =>
                (await service.CompleteStepAsync(id, step, ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Update)
            .WithSummary("Mark an onboarding step as done: Kyc, Terms or Nda.");

        auditors.MapPost("/{id:guid}/qualifications", (Guid id, HttpRequest http, AuditorService service, CancellationToken ct) =>
                SaveQualificationAsync(id, null, http, service, ct))
            .RequirePermission(Permissions.AuditorPool.Update)
            .WithSummary("Add a qualification as multipart form data: schemeCode, registrationNumber, validFrom, validTo, file.");

        auditors.MapPut("/{id:guid}/qualifications/{qualificationId:guid}",
                (Guid id, Guid qualificationId, HttpRequest http, AuditorService service, CancellationToken ct) =>
                    SaveQualificationAsync(id, qualificationId, http, service, ct))
            .RequirePermission(Permissions.AuditorPool.Update);

        auditors.MapDelete("/{id:guid}/qualifications/{qualificationId:guid}",
                async (Guid id, Guid qualificationId, AuditorService service, CancellationToken ct) =>
                    (await service.RemoveQualificationAsync(id, qualificationId, ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Update);

        auditors.MapGet("/{id:guid}/qualifications/{qualificationId:guid}/file",
                async (Guid id, Guid qualificationId, AuditorService service, CancellationToken ct) =>
                    ToFile(await service.OpenProofAsync(id, qualificationId, ct)))
            .RequirePermission(Permissions.AuditorPool.Read);

        auditors.MapPost("/{id:guid}/availability", async (Guid id, AvailabilityRequest request, AuditorService service, CancellationToken ct) =>
                (await service.AddAvailabilityAsync(id, request, ct)).ToHttp())
            .Validate<AvailabilityRequest>()
            .RequirePermission(Permissions.AuditorPool.Update);

        auditors.MapDelete("/{id:guid}/availability/{periodId:guid}", async (Guid id, Guid periodId, AuditorService service, CancellationToken ct) =>
                (await service.RemoveAvailabilityAsync(id, periodId, ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Update);

        // Who may see which value differs by field, so the service decides.
        auditors.MapPost("/{id:guid}/reveal", async (Guid id, RevealRequest request, AuditorService service, CancellationToken ct) =>
                (await service.RevealAsync(id, request, ct)).ToHttp())
            .Validate<RevealRequest>()
            .RequirePermission(Permissions.AuditorPool.Read);

        auditors.MapPost("/{id:guid}/id-document/open", async (Guid id, ReasonRequest request, AuditorService service, CancellationToken ct) =>
                ToFile(await service.OpenIdDocumentAsync(id, request, ct)))
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.AuditorPool.ReadKyc)
            .WithSummary("Download the identity document. The reason is written to the audit log.");
    }

    private static void MapCv(RouteGroupBuilder auditor)
    {
        auditor.MapPost("/cv", (Guid id, HttpRequest http, IOptions<JsonOptions> json, AuditorCvService service, CancellationToken ct) =>
                SaveCvAsync(id, null, http, json.Value, service, ct))
            .RequirePermission(Permissions.AuditorPool.Update)
            .WithSummary("Add a CV entry as multipart form data: a JSON part named payload, and file for the certificate.");

        auditor.MapPut("/cv/{entryId:guid}",
                (Guid id, Guid entryId, HttpRequest http, IOptions<JsonOptions> json, AuditorCvService service, CancellationToken ct) =>
                    SaveCvAsync(id, entryId, http, json.Value, service, ct))
            .RequirePermission(Permissions.AuditorPool.Update);

        auditor.MapDelete("/cv/{entryId:guid}", async (Guid id, Guid entryId, AuditorCvService service, CancellationToken ct) =>
                (await service.RemoveAsync(id, entryId, ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Update);

        auditor.MapGet("/cv/{entryId:guid}/file", async (Guid id, Guid entryId, AuditorCvService service, CancellationToken ct) =>
                ToFile(await service.OpenFileAsync(id, entryId, ct)))
            .RequirePermission(Permissions.AuditorPool.Read);

        auditor.MapPost("/past-audits", async (Guid id, HttpRequest http, AuditorCvService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Uploads.NotMultipart();
                }

                var form = await http.ReadFormAsync(ct);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                var request = new PastAuditRequest(
                    form["client"], form["schemeCode"], Uploads.ReadDate(form["auditedOn"]),
                    int.TryParse(form["manDays"], NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : null, form["role"]);
                return (await service.AddPastAuditAsync(id, request, file is null || content is null ? null : Uploads.ToUpload(file, content), ct)).ToHttp();
            })
            .RequirePermission(Permissions.AuditorPool.Update)
            .WithSummary("Add an audit done before joining, as multipart form data: client, schemeCode, auditedOn, manDays, role, file.");

        auditor.MapGet("/past-audits/{pastAuditId:guid}/file", async (Guid id, Guid pastAuditId, AuditorCvService service, CancellationToken ct) =>
                ToFile(await service.OpenPastAuditProofAsync(id, pastAuditId, ct)))
            .RequirePermission(Permissions.AuditorPool.Read);
    }

    private static void MapConduct(RouteGroupBuilder conduct)
    {
        // Auditors hold the pool permission for their own record, which is enough to read and accept the code.
        conduct.MapGet("/", async (ConductService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)))
            .RequirePermission(Permissions.AuditorPool.Read);

        conduct.MapPost("/", async (PublishConductRequest request, ConductService service, CancellationToken ct) =>
                (await service.PublishAsync(request, ct)).ToHttp())
            .Validate<PublishConductRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);

        conduct.MapPost("/remind", async (ConductService service, CancellationToken ct) => (await service.RemindAsync(ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Update);

        conduct.MapPost("/accept", async (AcceptConductRequest request, ConductService service, CancellationToken ct) =>
                (await service.AcceptAsync(request, ct)).ToHttp())
            .Validate<AcceptConductRequest>()
            .RequirePermission(Permissions.AuditorPool.Read);
    }

    private static void MapFirms(RouteGroupBuilder firms)
    {
        firms.MapGet("/", async (AuditFirmService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.AuditorPool.Read);

        firms.MapPost("/", (HttpRequest http, AuditFirmService service, CancellationToken ct) => SaveFirmAsync(null, http, service, ct))
            .RequirePermission(Permissions.AuditorPool.Create)
            .WithSummary("Add an audit firm as multipart form data: name, city, taxId, contactName, phone, email, status, contractFrom, contractTo, file.");

        firms.MapPut("/{id:guid}", (Guid id, HttpRequest http, AuditFirmService service, CancellationToken ct) => SaveFirmAsync(id, http, service, ct))
            .RequirePermission(Permissions.AuditorPool.Update);

        firms.MapGet("/{id:guid}/contract", async (Guid id, AuditFirmService service, CancellationToken ct) =>
                ToFile(await service.OpenContractAsync(id, ct)))
            .RequirePermission(Permissions.AuditorPool.Read);
    }

    private static IResult ToFile(Result<StoredFileContent> result) =>
        result.IsFailure ? result.Error.ToProblem() : Results.File(result.Value.Content, result.Value.Info.ContentType, result.Value.Info.FileName);

    private static async Task<IResult> SaveQualificationAsync(
        Guid id, Guid? qualificationId, HttpRequest http, AuditorService service, CancellationToken ct)
    {
        if (!http.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        await using var content = file?.OpenReadStream();
        var line = new QualificationLine(
            qualificationId, form["schemeCode"], form["registrationNumber"], Uploads.ReadDate(form["validFrom"]), Uploads.ReadDate(form["validTo"]), null);
        return (await service.SaveQualificationAsync(
            id, qualificationId, line, file is null || content is null ? null : Uploads.ToUpload(file, content), ct)).ToHttp();
    }

    private static async Task<IResult> SaveCvAsync(
        Guid id, Guid? entryId, HttpRequest http, JsonOptions json, AuditorCvService service, CancellationToken ct)
    {
        if (!http.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.ReadFormAsync(ct);
        if (ReadPayload<CvLine>(form, json) is not { } line)
        {
            return Error.Validation("request.missing_body", "The details are missing or cannot be read.").ToProblem();
        }

        var file = form.Files.GetFile("file");
        await using var content = file?.OpenReadStream();
        return (await service.SaveAsync(id, entryId, line, file is null || content is null ? null : Uploads.ToUpload(file, content), ct)).ToHttp();
    }

    private static T? ReadPayload<T>(IFormCollection form, JsonOptions json)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(form[PayloadPart].ToString(), json.SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<IResult> SaveFirmAsync(Guid? id, HttpRequest http, AuditFirmService service, CancellationToken ct)
    {
        if (!http.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        await using var content = file?.OpenReadStream();
        var request = new AuditFirmRequest(
            form["name"], form["city"], form["taxId"], form["contactName"], form["phone"], form["email"], form["status"],
            Uploads.ReadDate(form["contractFrom"]), Uploads.ReadDate(form["contractTo"]));
        return (await service.SaveAsync(id, request, file is null || content is null ? null : Uploads.ToUpload(file, content), ct)).ToHttp();
    }

    /// <summary>Reads the JSON part and the files, runs the handler, and closes the file streams afterwards.</summary>
    private static async Task<IResult> WithFormAsync(
        HttpContext http,
        JsonOptions json,
        Func<AuditorRequest, IReadOnlyDictionary<string, UploadFile>, Task<IResult>> handle,
        CancellationToken ct)
    {
        if (!http.Request.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.Request.ReadFormAsync(ct);
        if (ReadPayload<AuditorRequest>(form, json) is not { } request)
        {
            return Error.Validation("request.missing_body", "The auditor details are missing or cannot be read.").ToProblem();
        }

        List<Stream> streams = [];
        try
        {
            Dictionary<string, UploadFile> files = new(StringComparer.Ordinal);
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
