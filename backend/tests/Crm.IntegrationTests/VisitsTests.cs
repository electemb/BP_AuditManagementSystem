using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Scheduling.Contracts;
using static Crm.IntegrationTests.ApiClient;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class VisitsTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = QuotationsTests.Today;
    private const string Allocation = $"{Api}/allocation";
    private const string MyWork = $"{Api}/my-work";
    private const string Visits = $"{Api}/visits";
    private const string Expenses = $"{Api}/expenses";
    private static readonly string[] InApp = ["In-app"];

    // The test facility's pin, and a spot about 1.1 km north of it.
    private static readonly PositionRequest AtThePin = new(11.1085, 77.3411);
    private static readonly PositionRequest DownTheRoad = new(11.1185, 77.3411);

    [Fact]
    public async Task An_auditor_checks_in_claims_expenses_and_checks_out()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (reviewer, _) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (auditId, auditor, record) = await BookedAsync(factory, "UTR-VISIT-1", new SetDatesRequest("Unannounced", Today.AddDays(-2), Today.AddDays(9), Today, false));
        var other = await AuditorsTests.AcceptConductAsync(factory, (await NewAuditorAsync(operations)).Request);
        var url = $"{Visits}/{auditId}";

        // Before the arrival: the office sees a booked audit waiting, and a secret day stays sealed for those who may not know it.
        var waiting = (await (await admin.GetAsync(Visits)).ReadAsync<VisitListResponse>()).Items.Single(v => v.AuditId == auditId);
        Assert.Equal(("Pending", record.Id, true), (waiting.State, waiting.AuditorId, waiting.Date.Sealed));
        Assert.Null(waiting.Date.FirstDay);
        Assert.Equal(Today, (await (await operations.GetAsync(Visits)).ReadAsync<VisitListResponse>()).Items.Single(v => v.AuditId == auditId).Date.FirstDay);

        // The visits list is for the office. Finance works with expenses, not visits, and the reviewer the other way round.
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Visits)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Visits)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync(Expenses)).StatusCode);
        Assert.False((await (await finance.GetAsync(Expenses)).ReadAsync<ExpenseListResponse>()).CanApprove);

        // An auditor opens their own audit only, and sees its exact day.
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        var mine = await (await auditor.GetAsync(url)).ReadAsync<AuditVisitDetail>();
        Assert.Equal(Today, mine.Date.FirstDay);
        Assert.Null(mine.Visit);
        Assert.True(mine.Can is { Mine: true, CheckIn: true, CheckOut: false, AddExpense: false, Confirm: false, Approve: false });
        var page = await (await auditor.GetAsync($"{MyWork}/visits")).ReadAsync<MyVisitsResponse>();
        Assert.Equal(auditId, Assert.Single(page.Due).AuditId);
        Assert.Empty(page.OnSite);
        Assert.Equal(500, page.RadiusMetres);

        // No claim before the arrival, and no arrival without a location or for someone else's audit.
        await AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, "receipt.pdf")), "auditId");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-in", new PositionRequest(null, 200)), "Latitude", "Longitude");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-in", AtThePin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-in", AtThePin)).StatusCode);

        // A check-in far from the pin is kept and flagged, not refused.
        var arrived = await (await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-in", DownTheRoad)).ReadAsync<MyVisitLine>();
        Assert.Equal("Outside", arrived.State);
        Assert.NotNull(arrived.CheckInAt);
        Assert.Equal("visits.not_due", await (await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-in", AtThePin)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The day is no secret once the auditor is on site, and the audit is in progress.
        var open = await (await admin.GetAsync(url)).ReadAsync<AuditVisitDetail>();
        Assert.Equal(("InProgress", false, Today), (open.Status, open.Date.Sealed, open.Date.FirstDay!.Value));
        Assert.NotNull(open.Visit);
        Assert.True(open.Visit is { Manual: false, Outside: true, CheckOutAt: null });
        Assert.InRange(open.Visit.DistanceMetres!.Value, 1100, 1125);
        Assert.Equal(record.FullName, open.Visit.RecordedBy);
        Assert.True(open.Can is { Confirm: false, ConfirmFieldwork: false, Mine: false });
        Assert.True((await (await operations.GetAsync(url)).ReadAsync<AuditVisitDetail>()).Can is { ConfirmFieldwork: true, Approve: true });
        Assert.Null((await (await reviewer.GetAsync(url)).ReadAsync<AuditVisitDetail>()).Expenses);
        Assert.Equal("InProgress", Assert.Single((await (await auditor.GetAsync(MyWork)).ReadAsync<MyWorkResponse>()).Booked).Status);
        Assert.Equal(auditId, Assert.Single((await (await auditor.GetAsync($"{MyWork}/visits")).ReadAsync<MyVisitsResponse>()).OnSite).AuditId);

        // A claim needs a receipt, a sensible date, and for travel the two places.
        await AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, null)), "file");
        await AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, "receipt.exe")), "file");
        await AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, "receipt.pdf", Today.AddDays(1))), "spentOn");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Travel", 0, "receipt.pdf")), "From", "To", "Amount");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Gifts", 450, "receipt.pdf")), "Type");
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, "receipt.pdf"))).StatusCode);
        await AssertFieldAsync(await other.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, "receipt.pdf")), "auditId");

        var travel = await (await auditor.PostAsync(
                $"{MyWork}/expenses", Claim(auditId, "Travel", 1840.50m, "ticket.pdf", from: "Coimbatore", to: "Tiruppur", km: "54.5")))
            .ReadAsync<ExpenseLine>();
        Assert.Matches(@"^EX-\d{4}$", travel.Number);
        Assert.Equal(("Submitted", "Travel", "Coimbatore", "Tiruppur", 54.5m, 1840.50m, "ticket.pdf"),
            (travel.Status, travel.Type, travel.From, travel.To, travel.Kilometres, travel.Amount, travel.ReceiptFileName));
        var food = await (await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 450, "receipt.jpg", from: "Ignored"))).ReadAsync<ExpenseLine>();
        Assert.Null(food.From);
        var lodging = await (await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Lodging", 2600, "hotel.png"))).ReadAsync<ExpenseLine>();

        // The auditor sees their claims and the receipt. Another auditor sees neither.
        var claims = await (await auditor.GetAsync($"{MyWork}/expenses")).ReadAsync<MyExpensesResponse>();
        Assert.Equal(3, claims.Items.Count);
        Assert.Equal(auditId, Assert.Single(claims.Audits).AuditId);
        Assert.Empty((await (await other.GetAsync($"{MyWork}/expenses")).ReadAsync<MyExpensesResponse>()).Items);
        Assert.Equal(HttpStatusCode.OK, (await auditor.GetAsync($"{Expenses}/{travel.Id}/receipt")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Expenses}/{travel.Id}/receipt")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Expenses)).StatusCode);
        Assert.Equal(3, (await (await auditor.GetAsync(url)).ReadAsync<AuditVisitDetail>()).Expenses!.Count);

        // Finance reads claims and receipts. Only Operations decides, and a rejection needs a reason.
        Assert.Contains((await (await finance.GetAsync(Expenses)).ReadAsync<ExpenseListResponse>()).Items, e => e.Id == travel.Id && e.AuditorName == record.FullName);
        Assert.Equal("application/pdf", (await finance.GetAsync($"{Expenses}/{travel.Id}/receipt")).Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{Expenses}/{travel.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{Expenses}/{food.Id}/reject", new ReasonRequest("No bill"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{Expenses}/{travel.Id}/approve", null)).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{Expenses}/{food.Id}/reject", new ReasonRequest(" ")), "Reason");
        var rejected = await (await operations.PostAsJsonAsync($"{Expenses}/{food.Id}/reject", new ReasonRequest("The bill is not readable"))).ReadAsync<ExpenseLine>();
        Assert.Equal(("Rejected", "The bill is not readable"), (rejected.Status, rejected.Reason));
        Assert.Equal("expenses.decided", await (await operations.PostAsync($"{Expenses}/{food.Id}/approve", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("Approved", (await (await operations.PostAsync($"{Expenses}/{travel.Id}/approve", null)).ReadAsync<ExpenseLine>()).Status);

        // Approving several at once skips what is already decided.
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{Expenses}/approve", new ApproveExpensesRequest([])), "Ids");
        Assert.Equal(1, (await (await operations.PostAsJsonAsync($"{Expenses}/approve", new ApproveExpensesRequest([travel.Id, food.Id, lodging.Id])))
            .ReadAsync<ApprovedExpensesResponse>()).Approved);
        Assert.Equal("The bill is not readable", (await (await auditor.GetAsync($"{MyWork}/expenses")).ReadAsync<MyExpensesResponse>()).Items.Single(e => e.Id == food.Id).Reason);

        // Checking out ends fieldwork. The audit leaves the booked list and stays under earlier visits.
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-out", AtThePin)).StatusCode);
        var left = await (await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-out", AtThePin)).ReadAsync<MyVisitLine>();
        Assert.NotNull(left.CheckOutAt);
        Assert.Equal("visits.not_on_site", await (await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-out", AtThePin)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var done = await (await operations.GetAsync(url)).ReadAsync<AuditVisitDetail>();
        Assert.Equal("FieldworkDone", done.Status);
        Assert.True(done.Can is { Confirm: false, ConfirmFieldwork: false });
        Assert.Empty((await (await auditor.GetAsync(MyWork)).ReadAsync<MyWorkResponse>()).Booked);
        var after = await (await auditor.GetAsync($"{MyWork}/visits")).ReadAsync<MyVisitsResponse>();
        Assert.Equal((auditId, "Outside"), (Assert.Single(after.Earlier).AuditId, after.Earlier[0].State));
        Assert.Empty(after.OnSite);
        var row = (await (await reviewer.GetAsync(Visits)).ReadAsync<VisitListResponse>()).Items.Single(v => v.AuditId == auditId);
        Assert.Equal(("Outside", 1), (row.State, row.DaysOnSite));

        // A claim can still follow after the visit.
        (await auditor.PostAsync($"{MyWork}/expenses", Claim(auditId, "Food", 300, "receipt.pdf"))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Operations_confirm_a_visit_for_an_auditor_without_signal()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var planned = Today.AddDays(3);
        var (auditId, auditor, record) = await BookedAsync(factory, "UTR-VISIT-2", new SetDatesRequest("Announced", null, null, planned, true));
        var url = $"{Visits}/{auditId}";

        // Check-in opens on the day of the audit.
        Assert.Equal("visits.too_early", await (await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-in", AtThePin)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var page = await (await auditor.GetAsync($"{MyWork}/visits")).ReadAsync<MyVisitsResponse>();
        Assert.Empty(page.Due);
        Assert.Equal(auditId, page.Next?.AuditId);
        Assert.False((await (await auditor.GetAsync(url)).ReadAsync<AuditVisitDetail>()).Can.CheckIn);

        // Only Operations confirm for the auditor, with when they arrived and how that is known.
        Assert.True((await (await operations.GetAsync(url)).ReadAsync<AuditVisitDetail>()).Can.Confirm);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{url}/confirm", new ManualVisitRequest(Today, "00:00", "Called the site"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{url}/confirm", new ManualVisitRequest(Today, "00:00", "Called the site"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/confirm", new ManualVisitRequest(null, "9.30", " ")), "Date", "Time", "Reason");
        await AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/confirm", new ManualVisitRequest(Today.AddDays(1), "09:30", "Called the site")), "date");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{url}/fieldwork-done", new ReasonRequest("Left at six"))).StatusCode);
        Assert.Equal(
            "visits.not_on_site",
            await (await operations.PostAsJsonAsync($"{url}/fieldwork-done", new ReasonRequest("Left at six"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The audit date becomes the day the auditor arrived.
        var confirmed = await (await operations.PostAsJsonAsync($"{url}/confirm", new ManualVisitRequest(Today, "00:00", "Called the site manager")))
            .ReadAsync<AuditVisitDetail>();
        Assert.Equal(("InProgress", Today), (confirmed.Status, confirmed.Date.FirstDay!.Value));
        Assert.NotNull(confirmed.Visit);
        Assert.True(confirmed.Visit is { Manual: true, ManualReason: "Called the site manager", DistanceMetres: null, Outside: false });
        Assert.NotEqual(record.FullName, confirmed.Visit.RecordedBy);
        Assert.False(string.IsNullOrWhiteSpace(confirmed.Visit.RecordedBy));
        Assert.Equal("visits.not_due", await (await operations.PostAsJsonAsync($"{url}/confirm", new ManualVisitRequest(Today, "00:00", "Again"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("Manual", (await (await operations.GetAsync(Visits)).ReadAsync<VisitListResponse>()).Items.Single(v => v.AuditId == auditId).State);

        // The auditor is on site now, and can claim and check out as usual. Here Operations end the visit for them.
        Assert.True((await (await auditor.GetAsync(url)).ReadAsync<AuditVisitDetail>()).Can is { CheckOut: true, AddExpense: true });
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/fieldwork-done", new ReasonRequest(null)), "Reason");
        var done = await (await operations.PostAsJsonAsync($"{url}/fieldwork-done", new ReasonRequest("The auditor's phone was dead"))).ReadAsync<AuditVisitDetail>();
        Assert.Equal("FieldworkDone", done.Status);
        Assert.Equal("The auditor's phone was dead", done.Visit!.CheckOutReason);
        Assert.NotNull(done.Visit.CheckOutAt);
        Assert.NotNull(done.Visit.CheckOutBy);
        Assert.Equal("visits.not_on_site", await (await auditor.PostAsJsonAsync($"{MyWork}/audits/{auditId}/check-out", AtThePin)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    /// <summary>An audit that is paid for, dated, and accepted by a new employed auditor.</summary>
    internal static async Task<(Guid AuditId, HttpClient Auditor, AuditorResponse Record)> BookedAsync(
        CrmApiFactory factory, string reference, SetDatesRequest dates, AuditorRequest? auditorRequest = null)
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        (await admin.PostAsJsonAsync($"{Api}/rate-cards", QuotationsTests.Card())).EnsureSuccessStatusCode();
        var account = await (await admin.PostAsJsonAsync($"{Api}/bank-accounts", BillingTests.Rupees())).ReadAsync<BankAccountResponse>();

        var quotation = await QuotationsTests.SentAsync(sales, operations);
        var agreement = await (await sales.PostAsync(
                $"{Api}/quotations/{quotation.Summary.Id}/agreement", QuotationsTests.Acceptance("ESignature", "Priya Raman", Today, 100)))
            .ReadAsync<AgreementResponse>();
        (await factory.CreateClient().PostAsJsonAsync(
            QuotationsTests.Link(agreement.ClientLinkToken!), new ClientSignatureRequest("Priya Raman", true))).EnsureSuccessStatusCode();
        var signed = (await (await sales.GetAsync($"{Api}/agreements/{agreement.Summary.Id}")).ReadAsync<AgreementResponse>()).Proforma!;
        var proforma = (await (await finance.GetAsync($"{Api}/proformas/{signed.Id}")).ReadAsync<ProformaResponse>()).Summary;
        (await finance.PostAsync($"{Api}/payments", BillingTests.Payment(proforma.Id, proforma.Amount, reference, account.Id))).EnsureSuccessStatusCode();

        Guid? auditId = null;
        foreach (var item in (await (await operations.GetAsync(Allocation)).ReadAsync<AllocationListResponse>()).Items)
        {
            if ((await (await operations.GetAsync($"{Allocation}/{item.AuditId}")).ReadAsync<AllocationDetail>()).CompanyId == quotation.Summary.CompanyId)
            {
                auditId = item.AuditId;
            }
        }

        Assert.NotNull(auditId);
        var (request, record) = await NewAuditorAsync(operations, auditorRequest);
        var auditor = await AuditorsTests.AcceptConductAsync(factory, request);
        if (request.Employment != "FullTime")
        {
            (await operations.PostAsJsonAsync($"{Api}/auditors/{record.Id}/availability", new AvailabilityRequest("Available", null, Today, Today.AddDays(30)))).EnsureSuccessStatusCode();
        }

        (await operations.PutAsJsonAsync($"{Allocation}/{auditId}/dates", dates)).EnsureSuccessStatusCode();
        var offer = await (await operations.PostAsJsonAsync($"{Allocation}/{auditId}/offers", new SendOfferRequest(record.Id, null, 48, InApp, null)))
            .ReadAsync<OfferLine>();
        (await auditor.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/accept", new MyAcceptRequest(false, null, true))).EnsureSuccessStatusCode();
        return (auditId.Value, auditor, record);
    }

    private static async Task<(AuditorRequest Request, AuditorResponse Record)> NewAuditorAsync(HttpClient operations, AuditorRequest? given = null)
    {
        var request = given ?? AuditorsTests.Internal();
        return (request, await (await operations.PostAsync($"{Api}/auditors", AuditorsTests.Form(request))).ReadAsync<AuditorResponse>());
    }

    internal static MultipartFormDataContent Claim(
        Guid auditId, string type, decimal amount, string? fileName, DateOnly? on = null, string? from = null, string? to = null, string? km = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(auditId.ToString()), "auditId" },
            { new StringContent(type), "type" },
            { new StringContent(amount.ToString(CultureInfo.InvariantCulture)), "amount" },
            { new StringContent((on ?? Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), "spentOn" },
            { new StringContent("Paid on the way to the facility"), "description" },
        };
        foreach (var (name, value) in new[] { ("from", from), ("to", to), ("kilometres", km) })
        {
            if (value is not null)
            {
                form.Add(new StringContent(value), name);
            }
        }

        if (fileName is not null)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
        }

        return form;
    }

    /// <summary>Checks a rule the service applies itself, which names its field in lower case.</summary>
    private static Task AssertFieldAsync(HttpResponseMessage response, params string[] fields) => EnrollmentsTests.AssertFieldAsync(response, fields);
}
