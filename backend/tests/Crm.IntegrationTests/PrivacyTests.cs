using System.Net;
using System.Net.Http.Json;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PrivacyTests(CrmApiFactory factory)
{
    private const string Consents = $"{Api}/consents";
    private const string Requests = $"{Api}/data-requests";

    private static DateOnly Today => QuotationsTests.Today;

    [Fact]
    public async Task A_consent_is_withdrawn_one_purpose_at_a_time()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var quotation = await QuotationsTests.SentAsync(sales, operations);
        var companyId = quotation.Summary.CompanyId;
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Consents)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await sales.GetAsync($"{Api}/companies/kyc-expiring")).StatusCode);

        var mine = (await ListAsync(admin)).Where(c => c.CompanyId == companyId).ToList();
        var audit = mine.Single(c => c.Purpose == "AuditServices");
        Assert.Null(audit.WithdrawnAt);
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync($"{Consents}/{audit.Id}/withdraw", new ReasonRequest(" ")), "Reason");
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{Consents}/{audit.Id}/withdraw", new ReasonRequest("By phone"))).StatusCode);

        // The person's own link shows what they agreed to, and lets them take it back.
        var link = await (await admin.PostAsync($"{Consents}/{audit.Id}/link", null)).ReadAsync<ConsentLinkResponse>();
        var person = factory.CreateClient();
        var page = $"{Api}/public/consent-links/{link.Token}";
        Assert.Equal(mine.Count(c => c.SubjectName == audit.SubjectName), (await (await person.GetAsync(page)).ReadAsync<ClientConsentPage>()).Consents.Count);
        Assert.Equal(HttpStatusCode.NotFound, (await person.GetAsync($"{Api}/public/consent-links/nonsense")).StatusCode);
        var others = (await ListAsync(admin)).First(c => c.CompanyId != companyId || c.SubjectName != audit.SubjectName || c.Id != audit.Id);
        if (others.CompanyId != companyId)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await person.PostAsync($"{page}/consents/{others.Id}/withdraw", null)).StatusCode);
        }

        var after = await (await person.PostAsync($"{page}/consents/{audit.Id}/withdraw", null)).ReadAsync<ClientConsentPage>();
        Assert.NotNull(after.Consents.Single(c => c.Id == audit.Id).WithdrawnAt);
        Assert.Equal("consents.withdrawn", await (await admin.PostAsJsonAsync($"{Consents}/{audit.Id}/withdraw", new ReasonRequest("By phone"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.All((await ListAsync(admin)).Where(c => c.CompanyId == companyId && c.Id != audit.Id), c => Assert.Null(c.WithdrawnAt));

        // No new work for that purpose: the quotation that was made stays, a new one is refused.
        (await sales.PostAsJsonAsync($"{Api}/quotations/{quotation.Summary.Id}/rejection", new ReasonRequest("Starting again"))).EnsureSuccessStatusCode();
        var again = new QuotationRequest(quotation.Summary.EnrollmentId, Today, Today.AddDays(30), [new FeeLineRequest("Audit", 1, 1000)], 0, null, null);
        Assert.Equal("quotations.consent_withdrawn", await (await sales.PostAsJsonAsync($"{Api}/quotations", again)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // And a request through the same link, once however often it is sent.
        await EnrollmentsTests.AssertFieldAsync(await person.PostAsJsonAsync($"{page}/data-requests", new ClientDataRequest("Sell", "")), "Type", "Details");
        var receipt = await (await person.PostAsJsonAsync($"{page}/data-requests", new ClientDataRequest("Access", "A copy, please"))).ReadAsync<ClientDataRequestReceipt>();
        Assert.Equal(Today.AddDays(30), receipt.DueOn);
        Assert.Equal(receipt, await (await person.PostAsJsonAsync($"{page}/data-requests", new ClientDataRequest("Access", "A copy, please"))).ReadAsync<ClientDataRequestReceipt>());
        var asked = (await (await admin.GetAsync(Requests)).ReadAsync<DataRequestListResponse>()).Items.Single(r => r.Number == receipt.Number);
        Assert.True(asked is { FromClientLink: true, IdentityChecked: false, Status: "InProgress" });
        Assert.Equal("data_requests.identity_unchecked", await (await admin.PostAsync($"{Requests}/{asked.Id}/export", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_data_request_is_answered_and_exported()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var companyId = (await QuotationsTests.SentAsync(sales, operations)).Summary.CompanyId;
        var person = (await ListAsync(admin)).First(c => c.CompanyId == companyId).SubjectName;

        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Requests)).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(Requests, new DataRequestRequest(null, null, null, null, false, null)), "Type", "PersonName", "CompanyId", "ReceivedOn", "Details");
        var request = new DataRequestRequest("Access", person.ToUpperInvariant(), companyId, Today.AddDays(-5), true, "Export asked for by email");
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync(Requests, request with { ReceivedOn = Today.AddDays(1) }), "ReceivedOn");
        var recorded = await (await admin.PostAsJsonAsync(Requests, request)).ReadAsync<DataRequestLine>();
        Assert.True(recorded is { Status: "InProgress", FromClientLink: false } && recorded.DueOn == Today.AddDays(25));

        var export = await (await admin.PostAsync($"{Requests}/{recorded.Id}/export", null)).ReadAsync<PersonalDataExport>();
        Assert.Contains(export.Items, i => i is { Record: "Consent", Field: "Audit services" });

        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync($"{Requests}/{recorded.Id}/complete", new CompleteDataRequestRequest("", true)), "Outcome");
        var done = await (await admin.PostAsJsonAsync($"{Requests}/{recorded.Id}/complete", new CompleteDataRequestRequest("Sent by email", false))).ReadAsync<DataRequestLine>();
        Assert.Equal(("Completed", "Sent by email", Today), (done.Status, done.Outcome, done.CompletedOn!.Value));
        Assert.Equal(
            "data_requests.completed",
            await (await admin.PostAsJsonAsync($"{Requests}/{recorded.Id}/complete", new CompleteDataRequestRequest("Again", true))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Nothing is erased or changed for someone nobody has checked.
        var deletion = await (await admin.PostAsJsonAsync(Requests, request with { Type = "Deletion", IdentityChecked = false })).ReadAsync<DataRequestLine>();
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync($"{Requests}/{deletion.Id}/complete", new CompleteDataRequestRequest("Erased", false)), "IdentityChecked");
        Assert.Equal("data_requests.not_access", await (await admin.PostAsync($"{Requests}/{deletion.Id}/export", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    private static async Task<List<ConsentRegisterLine>> ListAsync(HttpClient admin) => await (await admin.GetAsync(Consents)).ReadAsync<List<ConsentRegisterLine>>();
}
