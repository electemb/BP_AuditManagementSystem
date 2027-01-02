using System.Net;
using System.Net.Http.Json;
using Crm.Identity.Contracts;
using Crm.Scheduling.Contracts;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PayablesTests(CrmApiFactory factory)
{
    private const string Payables = $"{Api}/payables";
    private const string MyWork = $"{Api}/my-work";

    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    [Fact]
    public async Task An_external_auditor_is_paid_the_fee_and_the_approved_expenses()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (employee, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var (auditId, auditor, record) = await VisitsTests.BookedAsync(
            factory, "UTR-PAY-1", new SetDatesRequest("Announced", null, null, Today, true), AuditorsTests.External() with { KycVerified = true, TermsSigned = true, NdaSigned = true });

        // Nothing is owed before fieldwork is done.
        Assert.DoesNotContain((await ListAsync(operations)).Items, p => p.AuditId == auditId);
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        var raised = (await ListAsync(operations)).Items.Single(p => p.AuditId == auditId);
        Assert.True(raised is { External: true, Status: "Raised", Expenses: 0, WaitingClaims: 0 } && raised.Fee > 0 && raised.Net == raised.Fee && raised.RaisedOn == Today);
        Assert.Single((await ListAsync(operations)).Items, p => p.AuditId == auditId);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Payables)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Payables)).StatusCode);
        Assert.Equal(new PayableRights(true, false, false), (await ListAsync(operations)).Can);
        Assert.Equal(new PayableRights(false, true, true), (await ListAsync(finance)).Can);

        // A claim that is not decided holds the approval up.
        var claim = await (await auditor.PostAsync($"{MyWork}/expenses", VisitsTests.Claim(auditId, "Food", 450, "receipt.pdf"))).ReadAsync<ExpenseLine>();
        var one = $"{Payables}/{raised.Id}";
        Assert.Equal("payables.claims_waiting", await (await operations.PostAsync($"{one}/approve", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal(
            new PayablesApprovedResponse(0, 1), await (await operations.PostAsJsonAsync($"{Payables}/approve", new PayableIdsRequest([raised.Id]))).ReadAsync<PayablesApprovedResponse>());
        (await operations.PostAsync($"{Api}/expenses/{claim.Id}/approve", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{one}/approve", null)).StatusCode);
        Assert.Equal("payables.not_approved", await (await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(0, Today, "Neft", "N1"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var approved = await (await operations.PostAsync($"{one}/approve", null)).ReadAsync<PayableDetail>();
        Assert.Equal(("Approved", 450m), (approved.Payable.Status, approved.Payable.Expenses));
        Assert.Equal(9000m, approved.Rate);
        Assert.Single(approved.Claims);
        Assert.Equal("payables.decided", await (await operations.PostAsync($"{one}/approve", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The amount is fixed now, so no more claims.
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsync($"{MyWork}/expenses", VisitsTests.Claim(auditId, "Food", 100, "receipt.pdf")), "auditId");
        Assert.DoesNotContain((await (await auditor.GetAsync($"{MyWork}/expenses")).ReadAsync<MyExpensesResponse>()).Audits, a => a.AuditId == auditId);

        // Finance records what was paid at the bank.
        await EnrollmentsTests.AssertFieldAsync(await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(-1, null, "Cash", " ")), "TaxDeducted", "PaidOn", "Mode", "Reference");
        await EnrollmentsTests.AssertFieldAsync(await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(raised.Fee + 1, Today, "Neft", "N1")), "taxDeducted");
        await EnrollmentsTests.AssertFieldAsync(await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(0, Today.AddDays(1), "Neft", "N1")), "paidOn");
        await EnrollmentsTests.AssertFieldAsync(await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(0, Today.AddDays(-1), "Neft", "N1")), "paidOn");
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(0, Today, "Neft", "N1"))).StatusCode);
        var paid = await (await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(approved.SuggestedTax, Today, "Neft", " N202701 "))).ReadAsync<PayableDetail>();
        Assert.True(paid is { Mode: "Neft", Payable: { Status: "Paid", Reference: "N202701" } });
        Assert.Equal(raised.Fee + 450m - approved.SuggestedTax, paid.Payable.Net);
        Assert.Equal("payables.not_approved", await (await finance.PostAsJsonAsync($"{one}/payment", new RecordPayoutRequest(0, Today, "Neft", "N2"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var mine = Assert.Single(await (await auditor.GetAsync($"{MyWork}/payments")).ReadAsync<List<PayableLine>>());
        Assert.Equal((record.Id, "Paid"), (mine.AuditorId, mine.Status));
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync($"{MyWork}/payments")).StatusCode);

        // The margin is for Finance and the Admin.
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.GetAsync($"{Payables}/margin")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{Payables}/margin")).StatusCode);
        var margin = (await (await finance.GetAsync($"{Payables}/margin")).ReadAsync<MarginResponse>()).Items.Single(m => m.AuditId == auditId);
        Assert.Equal("INR", margin.Currency);
        Assert.Equal(margin.Revenue - raised.Fee - 450m, margin.Margin);
    }

    [Fact]
    public async Task An_employee_without_expenses_is_owed_nothing()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-PAY-2", new SetDatesRequest("Announced", null, null, Today, true));
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        var raised = (await ListAsync(operations)).Items.Single(p => p.AuditId == auditId);
        Assert.True(raised is { External: false, Fee: 0, Net: 0 });
        var done = await (await operations.PostAsync($"{Payables}/{raised.Id}/approve", null)).ReadAsync<PayableDetail>();
        Assert.True(done is { Mode: null, Rate: null, Payable: { Status: "Paid", Reference: null } } && done.Payable.PaidOn == Today);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync($"{MyWork}/payments")).StatusCode);
    }

    private static async Task<PayableListResponse> ListAsync(HttpClient reader) => await (await reader.GetAsync(Payables)).ReadAsync<PayableListResponse>();
}
