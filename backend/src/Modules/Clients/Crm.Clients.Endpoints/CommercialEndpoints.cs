using Crm.Clients.Application.Commercial;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Results;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class CommercialEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        MapSettings(api);
        MapQuotations(api.MapGroup("/quotations").WithTags("Quotations"));
        MapAgreements(api.MapGroup("/agreements").WithTags("Agreements"));
        MapClientSigning(api.MapGroup("/public/agreement-links/{token}").WithTags("Client links"));
    }

    private static void MapSettings(IEndpointRouteBuilder api)
    {
        var profile = api.MapGroup("/business-profile").WithTags("Commercial settings");
        profile.MapGet("/", async (RateCardService service, CancellationToken ct) => Results.Ok(await service.GetProfileAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadSettings);
        profile.MapPut("/", async (BusinessProfileRequest request, RateCardService service, CancellationToken ct) =>
                (await service.UpdateProfileAsync(request, ct)).ToHttp())
            .Validate<BusinessProfileRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);

        profile.MapPost("/logo", async (HttpRequest http, BrandingService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Uploads.NotMultipart();
                }

                var file = (await http.ReadFormAsync(ct)).Files.GetFile("file");
                if (file is null)
                {
                    return Error.Validation("files.missing", "Choose the logo.").ToProblem();
                }

                await using var content = file.OpenReadStream();
                return (await service.SetLogoAsync(Uploads.ToUpload(file, content), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Administration.ManageSettings)
            .WithSummary("Upload the organisation's logo as multipart form data: file, a JPG or PNG up to 2 MB.");

        // Shown on the sign-in page, so no account is needed.
        var branding = api.MapGroup("/public/branding").WithTags("Branding");
        branding.MapGet("/", async (BrandingService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)))
            .AllowAnonymous();
        branding.MapGet("/logo", async (BrandingService service, CancellationToken ct) =>
            {
                var result = await service.OpenLogoAsync(ct);
                return result.IsFailure ? result.Error.ToProblem() : Results.File(result.Value.Content, result.Value.Info.ContentType);
            })
            .AllowAnonymous();

        var cards = api.MapGroup("/rate-cards").WithTags("Commercial settings");
        cards.MapGet("/", async (RateCardService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadSettings);
        cards.MapPost("/", async (RateCardRequest request, RateCardService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<RateCardRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);
        cards.MapPut("/{id:guid}", async (Guid id, RateCardRequest request, RateCardService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<RateCardRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);
        cards.MapPost("/{id:guid}/copy", async (Guid id, RateCardService service, CancellationToken ct) =>
                (await service.CopyAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageSettings);
    }

    private static void MapQuotations(RouteGroupBuilder quotations)
    {
        quotations.MapGet("/", async (QuotationService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Quotation.Read);

        quotations.MapGet("/options", async (QuotationService service, CancellationToken ct) => Results.Ok(await service.OptionsAsync(ct)))
            .RequirePermission(Permissions.Quotation.Create)
            .WithSummary("The approved enrollments a quotation can be made for, with the fees from the rate card.");

        quotations.MapGet("/{id:guid}", async (Guid id, QuotationService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Quotation.Read);

        quotations.MapPost("/", async (QuotationRequest request, QuotationService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<QuotationRequest>()
            .RequirePermission(Permissions.Quotation.Create);

        quotations.MapPut("/{id:guid}", async (Guid id, QuotationRequest request, QuotationService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<QuotationRequest>()
            .RequirePermission(Permissions.Quotation.Update)
            .WithSummary("Change a draft.");

        quotations.MapPost("/{id:guid}/revisions", async (Guid id, QuotationRequest request, QuotationService service, CancellationToken ct) =>
                (await service.ReviseAsync(id, request, ct)).ToHttp())
            .Validate<QuotationRequest>()
            .RequirePermission(Permissions.Quotation.Update)
            .WithSummary("Make the next revision of a quotation the client has seen.");

        quotations.MapDelete("/{id:guid}", async (Guid id, QuotationService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Quotation.Update);

        quotations.MapPost("/{id:guid}/send", async (Guid id, SendQuotationRequest request, QuotationService service, CancellationToken ct) =>
                (await service.SendAsync(id, request, ct)).ToHttp())
            .Validate<SendQuotationRequest>()
            .RequirePermission(Permissions.Quotation.Update);

        quotations.MapPost("/{id:guid}/discount-approval", async (Guid id, QuotationService service, CancellationToken ct) =>
                (await service.ApproveDiscountAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Quotation.ApproveDiscount);

        quotations.MapPost("/{id:guid}/rejection", async (Guid id, ReasonRequest request, QuotationService service, CancellationToken ct) =>
                (await service.RejectAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Quotation.Update);

        quotations.MapPost("/{id:guid}/agreement", async (Guid id, HttpRequest http, AgreementService service, CancellationToken ct) =>
                await WithAcceptanceAsync(http, upload => service.CreateAsync(id, upload, ct), ct))
            .RequirePermission(Permissions.Quotation.Update)
            .WithSummary("The client accepted: multipart form data with method, signatoryName, date, advancePercent and the signed file.");
    }

    private static void MapAgreements(RouteGroupBuilder agreements)
    {
        agreements.MapGet("/", async (AgreementService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Quotation.Read);

        agreements.MapGet("/{id:guid}", async (Guid id, AgreementService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Quotation.Read);

        agreements.MapPost("/{id:guid}/link", async (Guid id, AgreementService service, CancellationToken ct) =>
                (await service.IssueLinkAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Quotation.Update)
            .WithSummary("Make a new signing link for the client. The token is returned only here.");

        agreements.MapPost("/{id:guid}/signature", async (Guid id, HttpRequest http, AgreementService service, CancellationToken ct) =>
                await WithAcceptanceAsync(http, upload => service.RecordSignatureAsync(id, upload, ct), ct))
            .RequirePermission(Permissions.Quotation.Update)
            .WithSummary("Record the client's signature: multipart form data with date and the signed file.");

        agreements.MapGet("/{id:guid}/file", async (Guid id, AgreementService service, CancellationToken ct) =>
            {
                var result = await service.OpenSignedCopyAsync(id, ct);
                return result.IsFailure
                    ? result.Error.ToProblem()
                    : Results.File(result.Value.Content, result.Value.Info.ContentType, result.Value.Info.FileName);
            })
            .RequirePermission(Permissions.Quotation.Read);
    }

    /// <summary>Reached by a client with no account. The link's secret is the only thing that lets them in.</summary>
    private static void MapClientSigning(RouteGroupBuilder link)
    {
        link.MapGet("/", async (string token, AgreementService service, CancellationToken ct) =>
                (await service.GetForClientAsync(token, ct)).ToHttp())
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicForms);

        link.MapPost("/", async (string token, ClientSignatureRequest request, HttpContext http, AgreementService service, CancellationToken ct) =>
                (await service.SignByClientAsync(token, request, Uploads.OriginOf(http), ct)).ToHttp())
            .Validate<ClientSignatureRequest>()
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicForms);
    }

    private static async Task<IResult> WithAcceptanceAsync(
        HttpRequest http, Func<AcceptanceUpload, Task<Crm.SharedKernel.Results.Result<AgreementResponse>>> handle, CancellationToken ct)
    {
        if (!http.HasFormContentType)
        {
            return Uploads.NotMultipart();
        }

        var form = await http.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        await using var content = file?.OpenReadStream();
        var upload = new AcceptanceUpload(
            form["method"], form["signatoryName"], Uploads.ReadDate(form["date"]), Uploads.ReadInt(form["advancePercent"]),
            file is null || content is null ? null : Uploads.ToUpload(file, content));
        return (await handle(upload)).ToHttp();
    }
}
