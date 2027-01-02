using System.Globalization;
using Crm.Clients.Application.Billing;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

internal static class BillingEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        MapBankAccounts(api.MapGroup("/bank-accounts").WithTags("Commercial settings"));
        MapProformas(api.MapGroup("/proformas").WithTags("Proforma invoices"));
        MapPayments(api.MapGroup("/payments").WithTags("Payments received"));

        MapInvoices(api.MapGroup("/invoices").WithTags("Tax invoices"));

        api.MapPost("/agreements/{id:guid}/proforma", async (Guid id, BillingService service, CancellationToken ct) =>
                (await service.CreateForAgreementAsync(id, ct)).ToHttp())
            .WithTags("Proforma invoices")
            .RequirePermission(Permissions.Billing.Create)
            .WithSummary("Raise the proforma for a signed agreement that has none.");
    }

    private static void MapBankAccounts(RouteGroupBuilder accounts)
    {
        accounts.MapGet("/", async (BankAccountService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadSettings);
        accounts.MapPost("/", async (BankAccountRequest request, BankAccountService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttp())
            .Validate<BankAccountRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);
        accounts.MapPut("/{id:guid}", async (Guid id, BankAccountRequest request, BankAccountService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<BankAccountRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings);
        accounts.MapDelete("/{id:guid}", async (Guid id, BankAccountService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageSettings);
    }

    private static void MapProformas(RouteGroupBuilder proformas)
    {
        proformas.MapGet("/", async (BillingService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Billing.Read);

        proformas.MapGet("/{id:guid}", async (Guid id, BillingService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Billing.Read);

        proformas.MapPut("/{id:guid}/advance", async (Guid id, AdvanceRequest request, BillingService service, CancellationToken ct) =>
                (await service.ChangeAdvanceAsync(id, request, ct)).ToHttp())
            .Validate<AdvanceRequest>()
            .RequirePermission(Permissions.Billing.Update);

        proformas.MapPost("/{id:guid}/credit-exception", async (Guid id, HttpRequest http, BillingService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Uploads.NotMultipart();
                }

                var form = await http.ReadFormAsync(ct);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                var upload = new CreditUpload(
                    Uploads.ReadDate(form["payBy"]), form["reason"], file is null || content is null ? null : Uploads.ToUpload(file, content));
                return (await service.ApproveCreditAsync(id, upload, ct)).ToHttp();
            })
            .RequirePermission(Permissions.Billing.Update)
            .WithSummary("Approve a credit exception: multipart form data with payBy, reason and an optional file.");

        proformas.MapGet("/{id:guid}/credit-exception/file", async (Guid id, BillingService service, CancellationToken ct) =>
                ToFile(await service.OpenCreditFileAsync(id, ct)))
            .RequirePermission(Permissions.Billing.Read);
    }

    private static void MapPayments(RouteGroupBuilder payments)
    {
        payments.MapGet("/", async (BillingService service, CancellationToken ct) => Results.Ok(await service.ListPaymentsAsync(ct)))
            .RequirePermission(Permissions.Billing.Read);

        payments.MapGet("/options", async (BillingService service, CancellationToken ct) => Results.Ok(await service.OptionsAsync(ct)))
            .RequirePermission(Permissions.Billing.Create)
            .WithSummary("The proformas money can be received against, and the bank accounts.");

        payments.MapPost("/", async (HttpRequest http, BillingService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Uploads.NotMultipart();
                }

                var form = await http.ReadFormAsync(ct);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                var upload = new PaymentUpload(
                    ReadGuid(form["proformaId"]), ReadAmount(form["amount"]), Uploads.ReadDate(form["receivedOn"]), form["mode"],
                    form["reference"], ReadGuid(form["bankAccountId"]),
                    file is null || content is null ? null : Uploads.ToUpload(file, content));
                return (await service.RecordPaymentAsync(upload, ct)).ToHttp();
            })
            .RequirePermission(Permissions.Billing.Create)
            .WithSummary("Record a payment: multipart form data with proformaId, amount, receivedOn, mode, reference, bankAccountId and an optional file.");

        payments.MapGet("/{id:guid}/file", async (Guid id, BillingService service, CancellationToken ct) =>
                ToFile(await service.OpenAdviceAsync(id, ct)))
            .RequirePermission(Permissions.Billing.Read);
    }

    private static void MapInvoices(RouteGroupBuilder invoices)
    {
        invoices.MapGet("/", async (InvoiceService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Billing.Read);

        invoices.MapGet("/outstanding", async (InvoiceService service, CancellationToken ct) => Results.Ok(await service.OutstandingAsync(ct)))
            .RequirePermission(Permissions.Billing.Read)
            .WithSummary("What each client still owes on tax invoices, by days past the due date.");

        invoices.MapGet("/{id:guid}", async (Guid id, InvoiceService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Billing.Read);

        invoices.MapPost("/", async (CreateInvoiceRequest request, InvoiceService service, CancellationToken ct) =>
                (await service.CreateAsync(request.ProformaId, ct)).ToHttp())
            .RequirePermission(Permissions.Billing.Create)
            .WithSummary("Raise the tax invoice for a proforma. The number is final.");

        invoices.MapPost("/{id:guid}/credit-notes", async (Guid id, CreditNoteRequest request, InvoiceService service, CancellationToken ct) =>
                (await service.IssueCreditNoteAsync(id, request, ct)).ToHttp())
            .Validate<CreditNoteRequest>()
            .RequirePermission(Permissions.Billing.Update);

        invoices.MapPost("/{id:guid}/irn", async (Guid id, InvoiceService service, CancellationToken ct) =>
                (await service.MarkRegisteredAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Billing.Update)
            .WithSummary("Record that the invoice has been registered on the e-invoice portal.");
    }

    private static Guid? ReadGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;

    private static decimal? ReadAmount(string? value) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    private static IResult ToFile(Result<StoredFileContent> result) =>
        result.IsFailure
            ? result.Error.ToProblem()
            : Results.File(result.Value.Content, result.Value.Info.ContentType, result.Value.Info.FileName);
}
