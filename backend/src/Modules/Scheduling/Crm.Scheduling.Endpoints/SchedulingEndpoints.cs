using System.Globalization;
using Crm.Identity.Contracts;
using Crm.Scheduling.Application;
using Crm.Scheduling.Contracts;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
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
        MapAudits(api.MapGroup("/audits").WithTags("Audits"));
        MapOffers(api.MapGroup("/offers").WithTags("Offers"));
        MapSettings(api.MapGroup("/allocation-settings").WithTags("Allocation"));
        MapMyWork(api.MapGroup("/my-work").WithTags("My work"));
        MapVisits(api.MapGroup("/visits").WithTags("Visits"));
        MapExpenses(api.MapGroup("/expenses").WithTags("Expenses"));
        MapPayables(api.MapGroup("/payables").WithTags("Payables"));
        MapReviews(api.MapGroup("/reviews").WithTags("Internal review"));
        MapPortal(api.MapGroup("/portal").WithTags("Portal tracking"));
        MapFindings(api.MapGroup("/findings").WithTags("Findings"));
        MapClientReport(api.MapGroup("/public/report-links/{token}").WithTags("Client links"));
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

    private static void MapAudits(RouteGroupBuilder audits)
    {
        audits.MapGet("/", async (AuditService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Scheduling.Read)
            .WithSummary("Every audit, with its dates as the reader may see them.");

        audits.MapGet("/calendar", async (CalendarService service, CancellationToken ct) => (await service.GetAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Scheduling.Read)
            .WithSummary("Audits that have dates, and the leave of every active auditor.");

        audits.MapGet("/{auditId:guid}", async (Guid auditId, AuditService service, CancellationToken ct) => (await service.GetAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Scheduling.Read)
            .WithSummary("One audit with its facility, linked records, offers and history.");

        audits.MapPost("/{auditId:guid}/reschedule", async (Guid auditId, RescheduleRequest request, AuditService service, CancellationToken ct) =>
                (await service.RescheduleAsync(auditId, request, ct)).ToHttp())
            .Validate<RescheduleRequest>()
            .RequirePermission(Permissions.Scheduling.Update)
            .WithSummary("Move a booked audit. Its auditor is taken off when they cannot take the new dates.");

        audits.MapPost("/{auditId:guid}/reassign", async (Guid auditId, ReasonRequest request, AuditService service, CancellationToken ct) =>
                (await service.ReassignAsync(auditId, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Scheduling.Update);

        audits.MapPost("/{auditId:guid}/cancel", async (Guid auditId, CancelAuditRequest request, AuditService service, CancellationToken ct) =>
                (await service.CancelAsync(auditId, request, ct)).ToHttp())
            .Validate<CancelAuditRequest>()
            .RequirePermission(Permissions.Scheduling.Update)
            .WithSummary("Call off an audit that has not started. This is final.");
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

        MapMyVisits(work);
    }

    /// <summary>Check-in and check-out from the auditor's phone, and the auditor's own claims.</summary>
    private static void MapMyVisits(RouteGroupBuilder work)
    {
        work.MapGet("/visits", async (MyVisitService service, CancellationToken ct) => (await service.GetAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Visits.Read);

        work.MapPost("/audits/{auditId:guid}/check-in", async (Guid auditId, PositionRequest request, MyVisitService service, CancellationToken ct) =>
                (await service.CheckInAsync(auditId, request, ct)).ToHttp())
            .Validate<PositionRequest>()
            .RequirePermission(Permissions.Visits.Create)
            .WithSummary("Arrive at the facility. The distance from the facility pin is kept, and flagged when it is too far.");

        work.MapPost("/audits/{auditId:guid}/check-out", async (Guid auditId, PositionRequest request, MyVisitService service, CancellationToken ct) =>
                (await service.CheckOutAsync(auditId, request, ct)).ToHttp())
            .Validate<PositionRequest>()
            .RequirePermission(Permissions.Visits.Update)
            .WithSummary("Leave the facility, which ends fieldwork.");

        work.MapGet("/expenses", async (ExpenseService service, CancellationToken ct) => (await service.MineAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Expenses.Read);

        work.MapGet("/payments", async (PayableService service, CancellationToken ct) => (await service.MineAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Payables.Read)
            .WithSummary("What the signed-in auditor is owed and has been paid.");

        work.MapPost("/expenses", async (HttpRequest http, ExpenseService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Results.Problem("Send this as multipart form data.", statusCode: StatusCodes.Status415UnsupportedMediaType);
                }

                var form = await http.ReadFormAsync(ct);
                var request = new ExpenseRequest(
                    Guid.TryParse(form["auditId"], out var auditId) ? auditId : null,
                    form["type"], form["from"], form["to"], ReadNumber(form["kilometres"]),
                    DateOnly.TryParseExact(form["spentOn"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null,
                    ReadNumber(form["amount"]), form["description"]);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                return (await service.SubmitAsync(
                    request, file is null || content is null ? null : new UploadFile(content, file.FileName, ContentTypeOf(file.FileName), file.Length), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Expenses.Create)
            .WithSummary("Claim an expense, as multipart form data: auditId, type, from, to, kilometres, spentOn, amount, description, file.");
    }

    private static void MapVisits(RouteGroupBuilder visits)
    {
        visits.MapGet("/", async (VisitService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Visits.Read)
            .WithSummary("Audits an auditor has arrived at, and booked audits still to be visited.");

        visits.MapGet("/{auditId:guid}", async (Guid auditId, VisitService service, CancellationToken ct) => (await service.GetAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Visits.Read)
            .WithSummary("One audit with its visit and claims. An auditor can open only their own.");

        visits.MapPost("/{auditId:guid}/confirm", async (Guid auditId, ManualVisitRequest request, VisitService service, CancellationToken ct) =>
                (await service.ConfirmAsync(auditId, request, ct)).ToHttp())
            .Validate<ManualVisitRequest>()
            .RequirePermission(Permissions.Visits.Update)
            .WithSummary("Confirm the arrival for an auditor who could not check in.");

        visits.MapPost("/{auditId:guid}/fieldwork-done", async (Guid auditId, ReasonRequest request, VisitService service, CancellationToken ct) =>
                (await service.ConfirmFieldworkAsync(auditId, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Visits.Update)
            .WithSummary("Confirm the end of fieldwork for an auditor who could not check out.");
    }

    private static void MapExpenses(RouteGroupBuilder expenses)
    {
        expenses.MapGet("/", async (ExpenseService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Expenses.Read);

        expenses.MapPost("/approve", async (ApproveExpensesRequest request, ExpenseService service, CancellationToken ct) =>
                (await service.ApproveManyAsync(request, ct)).ToHttp())
            .Validate<ApproveExpensesRequest>()
            .RequirePermission(Permissions.Expenses.Approve);

        expenses.MapPost("/{id:guid}/approve", async (Guid id, ExpenseService service, CancellationToken ct) => (await service.ApproveAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Expenses.Approve);

        expenses.MapPost("/{id:guid}/reject", async (Guid id, ReasonRequest request, ExpenseService service, CancellationToken ct) =>
                (await service.RejectAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Expenses.Approve);

        expenses.MapGet("/{id:guid}/receipt", async (Guid id, ExpenseService service, CancellationToken ct) =>
                ToFile(await service.OpenReceiptAsync(id, ct)))
            .RequirePermission(Permissions.Expenses.Read);
    }

    /// <summary>The internal review, by audit. An auditor reaches only their own audits.</summary>
    private static void MapReviews(RouteGroupBuilder reviews)
    {
        reviews.MapGet("/", async (ReviewService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Review.Read)
            .WithSummary("Every audit that was sent for internal review.");

        reviews.MapGet("/{auditId:guid}", async (Guid auditId, ReviewService service, CancellationToken ct) => (await service.GetAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Review.Read)
            .WithSummary("The internal review of one audit, and what the reader may do next.");

        reviews.MapPost("/{auditId:guid}/send", async (Guid auditId, HttpRequest http, ReviewService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Results.Problem("Send this as multipart form data.", statusCode: StatusCodes.Status415UnsupportedMediaType);
                }

                var form = await http.ReadFormAsync(ct);
                var request = new SendReviewRequest(Guid.TryParse(form["reviewerId"], out var reviewerId) ? reviewerId : null, form["note"]);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                return (await service.SendAsync(
                    auditId, request,
                    file is null || content is null ? null : new UploadFile(content, file.FileName, ContentTypeOf(file.FileName), file.Length), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Send the audit to a Reviewer, as multipart form data: reviewerId, note, and the draft report as file.");

        reviews.MapPost("/{auditId:guid}/approve", async (Guid auditId, ApproveReviewRequest request, ReviewService service, CancellationToken ct) =>
                (await service.ApproveAsync(auditId, request, ct)).ToHttp())
            .Validate<ApproveReviewRequest>()
            .RequirePermission(Permissions.Review.Approve);

        reviews.MapPost("/{auditId:guid}/return", async (Guid auditId, ReasonRequest request, ReviewService service, CancellationToken ct) =>
                (await service.ReturnAsync(auditId, request, ct)).ToHttp())
            .Validate<ReasonRequest>()
            .RequirePermission(Permissions.Review.Approve);

        reviews.MapGet("/{auditId:guid}/draft", async (Guid auditId, ReviewService service, CancellationToken ct) =>
                ToFile(await service.OpenDraftAsync(auditId, ct)))
            .RequirePermission(Permissions.Review.Read);
    }

    /// <summary>Where audits stand on the portal of their scheme. An auditor reaches only their own audits.</summary>
    private static void MapPortal(RouteGroupBuilder portal)
    {
        portal.MapGet("/", async (PortalService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Portal.Read)
            .WithSummary("Every audit after fieldwork. Sales see those whose report is released.");

        portal.MapGet("/{auditId:guid}", async (Guid auditId, PortalService service, CancellationToken ct) => (await service.GetAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Portal.Read);

        portal.MapPut("/{auditId:guid}/reference", async (Guid auditId, PortalReferenceRequest request, PortalService service, CancellationToken ct) =>
                (await service.SaveReferenceAsync(auditId, request, ct)).ToHttp())
            .Validate<PortalReferenceRequest>()
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Add or correct where the audit is on the portal, after fieldwork.");

        portal.MapPost("/{auditId:guid}/stage", async (Guid auditId, PortalStageRequest request, PortalService service, CancellationToken ct) =>
                (await service.MoveAsync(auditId, request, ct)).ToHttp())
            .Validate<PortalStageRequest>()
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Record that a later stage is reached. Stages in between count as reached on the same day.");

        portal.MapPost("/{auditId:guid}/submission", async (Guid auditId, PortalSubmissionRequest request, PortalService service, CancellationToken ct) =>
                (await service.SubmitAsync(auditId, request, ct)).ToHttp())
            .Validate<PortalSubmissionRequest>()
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Record that the audit was submitted on the portal, after an approved review where the scheme needs one.");

        portal.MapPost("/{auditId:guid}/release", async (Guid auditId, HttpRequest http, PortalService service, CancellationToken ct) =>
            {
                if (!http.HasFormContentType)
                {
                    return Results.Problem("Send this as multipart form data.", statusCode: StatusCodes.Status415UnsupportedMediaType);
                }

                var form = await http.ReadFormAsync(ct);
                var request = new ReleaseReportRequest(
                    form["method"], DateOnly.TryParseExact(form["publishedOn"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null);
                var file = form.Files.GetFile("file");
                await using var content = file?.OpenReadStream();
                return (await service.ReleaseAsync(
                    auditId, request,
                    file is null || content is null ? null : new UploadFile(content, file.FileName, ContentTypeOf(file.FileName), file.Length), ct)).ToHttp();
            })
            .RequirePermission(Permissions.Release.Create)
            .WithSummary("Release the report, as multipart form data: method, publishedOn, and the report as file for a secure link.");

        portal.MapPost("/{auditId:guid}/link", async (Guid auditId, PortalService service, CancellationToken ct) => (await service.IssueLinkAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Release.Update)
            .WithSummary("Make a new link to the stored report for the client. Any earlier link stops working.");

        portal.MapPost("/{auditId:guid}/remind", async (Guid auditId, PortalService service, CancellationToken ct) => (await service.RemindAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Portal.Update);

        portal.MapGet("/{auditId:guid}/report", async (Guid auditId, PortalService service, CancellationToken ct) => ToFile(await service.OpenReportAsync(auditId, ct)))
            .RequirePermission(Permissions.Release.Read);
    }

    private static void MapPayables(RouteGroupBuilder payables)
    {
        payables.MapGet("/", async (PayableService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Payables.Read)
            .WithSummary("What auditors are owed. One is raised when the fieldwork of an audit ends.");

        payables.MapGet("/margin", async (PayableService service, CancellationToken ct) => (await service.MarginAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Billing.ReadMargin)
            .WithSummary("What each audit earned and cost.");

        payables.MapGet("/{id:guid}", async (Guid id, PayableService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Payables.Read);

        payables.MapPost("/approve", async (PayableIdsRequest request, PayableService service, CancellationToken ct) => (await service.ApproveManyAsync(request, ct)).ToHttp())
            .Validate<PayableIdsRequest>()
            .RequirePermission(Permissions.Payables.Approve);

        payables.MapPost("/{id:guid}/approve", async (Guid id, PayableService service, CancellationToken ct) => (await service.ApproveAsync(id, ct)).ToHttp())
            .RequirePermission(Permissions.Payables.Approve)
            .WithSummary("Fix the amount, once every claim of the audit is decided.");

        payables.MapPost("/{id:guid}/payment", async (Guid id, RecordPayoutRequest request, PayableService service, CancellationToken ct) =>
                (await service.PayAsync(id, request, ct)).ToHttp())
            .Validate<RecordPayoutRequest>()
            .RequirePermission(Permissions.Payables.Update)
            .WithSummary("Record a payment that was made at the bank.");
    }

    private static void MapFindings(RouteGroupBuilder findings)
    {
        findings.MapGet("/", async (FindingService service, CancellationToken ct) => (await service.ListAsync(ct)).ToHttp())
            .RequirePermission(Permissions.Portal.Read)
            .WithSummary("The findings of every released audit.");

        findings.MapGet("/audits/{auditId:guid}", async (Guid auditId, FindingService service, CancellationToken ct) => (await service.GetAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Portal.Read);

        findings.MapPost("/audits/{auditId:guid}", async (Guid auditId, FindingRequest request, FindingService service, CancellationToken ct) =>
                (await service.AddAsync(auditId, request, ct)).ToHttp())
            .Validate<FindingRequest>()
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Add a finding from the portal, after the report is released. The first one opens the findings of the audit.");

        findings.MapPost("/audits/{auditId:guid}/close", async (Guid auditId, FindingService service, CancellationToken ct) => (await service.CloseAuditAsync(auditId, ct)).ToHttp())
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Close the audit, once none of its findings is open. This is final.");

        findings.MapPut("/{id:guid}", async (Guid id, FindingRequest request, FindingService service, CancellationToken ct) => (await service.ChangeAsync(id, request, ct)).ToHttp())
            .Validate<FindingRequest>()
            .RequirePermission(Permissions.Portal.Update);

        findings.MapPost("/{id:guid}/status", async (Guid id, FindingStatusRequest request, FindingService service, CancellationToken ct) =>
                (await service.MoveAsync(id, request, ct)).ToHttp())
            .Validate<FindingStatusRequest>()
            .RequirePermission(Permissions.Portal.Update)
            .WithSummary("Copy the status from the portal: Submitted, Closed, or Open to open a closed finding again.");

        findings.MapPost("/close", async (FindingIdsRequest request, FindingService service, CancellationToken ct) => (await service.CloseManyAsync(request, ct)).ToHttp())
            .Validate<FindingIdsRequest>()
            .RequirePermission(Permissions.Portal.Update);

        findings.MapPost("/remind", async (FindingIdsRequest request, FindingService service, CancellationToken ct) => (await service.RemindAsync(request, ct)).ToHttp())
            .Validate<FindingIdsRequest>()
            .RequirePermission(Permissions.Portal.Update);
    }

    /// <summary>The report for a client with no account. The secret in the link is what lets them in.</summary>
    private static void MapClientReport(RouteGroupBuilder link)
    {
        link.MapGet("/", async (string token, PortalService service, CancellationToken ct) => (await service.GetForClientAsync(token, ct)).ToHttp())
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicForms);

        link.MapGet("/file", async (string token, PortalService service, CancellationToken ct) => ToFile(await service.OpenForClientAsync(token, ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicForms);
    }

    private static IResult ToFile(Result<StoredFileContent> result) =>
        result.IsFailure ? result.Error.ToProblem() : Results.File(result.Value.Content, result.Value.Info.ContentType, result.Value.Info.FileName);

    private static decimal? ReadNumber(string? value) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Decided from the file name, because the browser's claim about the type is not to be trusted.</summary>
    private static string ContentTypeOf(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        _ => "application/octet-stream",
    };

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
