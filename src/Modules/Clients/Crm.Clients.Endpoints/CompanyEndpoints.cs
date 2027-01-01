using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class CompanyEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var companies = api.MapGroup("/companies").WithTags("Companies");

        companies.MapGet("/", async (CompanyService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Enrollment.Read);

        companies.MapGet("/{id:guid}", async (Guid id, CompanyService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Read);

        companies.MapPost("/", async (CompanyRequest request, CompanyService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<CompanyRequest>()
            .RequirePermission(Permissions.Enrollment.Create);

        companies.MapPut("/{id:guid}", async (Guid id, CompanyRequest request, CompanyService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<CompanyRequest>()
            .RequirePermission(Permissions.Enrollment.Update);

        companies.MapPost("/{id:guid}/deactivate", async (Guid id, CompanyService service, CancellationToken ct) =>
                (await service.MarkInactiveAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Update);

        companies.MapDelete("/{id:guid}", async (Guid id, CompanyService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Delete)
            .WithSummary("Delete a company that nothing else is linked to.");

        MapContacts(companies.MapGroup("/{id:guid}/contacts"));
        MapKyc(companies.MapGroup("/{id:guid}/kyc"));
    }

    private static void MapContacts(RouteGroupBuilder contacts)
    {
        contacts.MapPost("/", async (Guid id, ContactRequest request, CompanyService service, CancellationToken ct) =>
                (await service.SaveContactAsync(id, null, request, ct)).ToHttp())
            .Validate<ContactRequest>()
            .RequirePermission(Permissions.Enrollment.Update);

        contacts.MapPut("/{contactId:guid}", async (Guid id, Guid contactId, ContactRequest request, CompanyService service, CancellationToken ct) =>
                (await service.SaveContactAsync(id, contactId, request, ct)).ToHttp())
            .Validate<ContactRequest>()
            .RequirePermission(Permissions.Enrollment.Update);

        contacts.MapDelete("/{contactId:guid}", async (Guid id, Guid contactId, CompanyService service, CancellationToken ct) =>
                (await service.RemoveContactAsync(id, contactId, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.Update);

        contacts.MapPost("/{contactId:guid}/reveal", async (Guid id, Guid contactId, RevealRequest request, CompanyService service, CancellationToken ct) =>
                (await service.RevealContactAsync(id, contactId, request, ct)).ToHttp())
            .Validate<RevealRequest>()
            .RequirePermission(Permissions.Enrollment.ViewUnmasked);
    }

    private static void MapKyc(RouteGroupBuilder kyc)
    {
        kyc.MapPost("/", async (Guid id, HttpRequest http, KycService service, CancellationToken ct) =>
                await SaveAsync(id, null, http, service, ct))
            .RequirePermission(Permissions.Enrollment.Update)
            .WithSummary("Upload a KYC document as multipart form data: type, number, issuedOn, expiresOn, file.");

        kyc.MapPut("/{documentId:guid}", async (Guid id, Guid documentId, HttpRequest http, KycService service, CancellationToken ct) =>
                await SaveAsync(id, documentId, http, service, ct))
            .RequirePermission(Permissions.Enrollment.Update)
            .WithSummary("Edit a KYC document or replace its file. It must then be verified again.");

        kyc.MapPost("/{documentId:guid}/verify", async (Guid id, Guid documentId, KycService service, CancellationToken ct) =>
                (await service.VerifyAsync(id, documentId, ct)).ToHttp())
            .RequirePermission(Permissions.Enrollment.VerifyKyc);

        // Who may open a document depends on the company's owner, so the service decides.
        kyc.MapPost("/{documentId:guid}/reveal", async (Guid id, Guid documentId, ReasonRequest request, KycService service, CancellationToken ct) =>
                (await service.RevealNumberAsync(id, documentId, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Enrollment.Read);

        kyc.MapPost("/{documentId:guid}/open", async (Guid id, Guid documentId, ReasonRequest request, KycService service, CancellationToken ct) =>
            {
                var result = await service.OpenAsync(id, documentId, request, ct);
                return result.IsFailure
                    ? result.Error.ToProblem()
                    : Results.File(result.Value.Content, result.Value.Info.ContentType, result.Value.Info.FileName);
            })
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Enrollment.Read)
            .WithSummary("Download the file. The reason is written to the audit log.");

        kyc.MapDelete("/{documentId:guid}", async (Guid id, Guid documentId, [FromBody] ReasonRequest request, KycService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, documentId, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Enrollment.Update);
    }

    private static async Task<IResult> SaveAsync(Guid companyId, Guid? documentId, HttpRequest http, KycService service, CancellationToken ct)
    {
        if (!http.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        await using var content = file?.OpenReadStream();
        var upload = new KycUpload(
            form["type"], form["number"], Uploads.ReadDate(form["issuedOn"]), Uploads.ReadDate(form["expiresOn"]),
            file is null || content is null ? null : Uploads.ToUpload(file, content));
        return (await service.SaveAsync(companyId, documentId, upload, ct)).ToHttp();
    }
}
