using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class QuotationsTests(CrmApiFactory factory)
{
    internal static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5));
    private static readonly string[] Categories =
    [
        "LitigationSearch", "PollutionBoardNotices", "MediaAndNgoReports", "PreviousAuditResults", "SanctionsAndBlacklist", "AuditorConflicts",
    ];

    private const string Quotations = $"{Api}/quotations";
    private const string Agreements = $"{Api}/agreements";
    private const string RateCards = $"{Api}/rate-cards";

    [Fact]
    public async Task An_admin_keeps_the_business_details_and_rate_cards()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);

        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(RateCards)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsJsonAsync(RateCards, Card())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync($"{Api}/business-profile")).StatusCode);

        var profile = await (await admin.GetAsync($"{Api}/business-profile")).ReadAsync<BusinessProfileResponse>();
        Assert.Equal("Tamil Nadu", profile.State);
        Assert.Equal(10m, profile.DiscountLimitPercent);
        var details = new BusinessProfileRequest(
            "Audit CRM",
            "Blue Planet Assurance", "Blue Planet Assurance Private Limited", "33aakck7310m1z4", "aakck7310m", "Tamil Nadu", "+91 422 555 0142",
            "accounts@blueplanet.example", "118 Avinashi Road, Coimbatore 641004", 100, 10, 18, "998349", "AD330426001184X");
        await EnrollmentsTests.AssertFieldAsync(
            await admin.PutAsJsonAsync($"{Api}/business-profile", details with { AppName = " ", Gstin = "33", Pan = "x", State = "Atlantis", AdvancePercent = 101 }),
            "AppName", "Gstin", "Pan", "State", "AdvancePercent");
        var saved = await (await admin.PutAsJsonAsync($"{Api}/business-profile", details)).ReadAsync<BusinessProfileResponse>();
        Assert.Equal("33AAKCK7310M1Z4", saved.Gstin);
        Assert.NotNull(saved.UpdatedAt);

        // The name and logo are shown on the sign-in page, so anyone may read them. Only an Admin changes them.
        var logo = $"{Api}/business-profile/logo";
        var anyone = factory.CreateClient();
        Assert.Equal("Audit CRM", (await (await anyone.GetAsync($"{Api}/public/branding")).ReadAsync<BrandingResponse>()).AppName);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync(logo, EnrollmentsTests.Form(new { }, ("file", "logo.png")))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsync(logo, EnrollmentsTests.Form(new { }, ("file", "logo.pdf"))), "file");
        var withLogo = await (await admin.PostAsync(logo, EnrollmentsTests.Form(new { }, ("file", "logo.png")))).ReadAsync<BusinessProfileResponse>();
        Assert.Equal("logo.png", withLogo.LogoFileName);
        Assert.NotNull((await (await anyone.GetAsync($"{Api}/public/branding")).ReadAsync<BrandingResponse>()).LogoId);
        Assert.Equal("image/png", (await anyone.GetAsync($"{Api}/public/branding/logo")).Content.Headers.ContentType?.MediaType);

        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(RateCards, Card() with { SchemeCode = "NOPE" }), "SchemeCode");
        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(RateCards, Card() with { Region = "Mars", DayRate = 0, ValidTo = Today.AddYears(-2), Bands = [] }),
            "Region", "DayRate", "ValidTo", "Bands");
        var created = await (await admin.PostAsJsonAsync(RateCards, Card() with { SchemeCode = "higg", Region = "International" }))
            .ReadAsync<RateCardResponse>();
        Assert.Equal("HIGG", created.SchemeCode);
        Assert.Equal("USD", created.Currency);
        Assert.Equal([200, 500, 1000, 99999], created.Bands.Select(b => b.WorkersUpTo));

        var changed = await (await admin.PutAsJsonAsync($"{RateCards}/{created.Id}", Card() with { SchemeCode = "HIGG", Region = "International", DayRate = 450 }))
            .ReadAsync<RateCardResponse>();
        Assert.Equal(450m, changed.DayRate);
        var copy = await (await admin.PostAsync($"{RateCards}/{created.Id}/copy", null)).ReadAsync<RateCardResponse>();
        Assert.NotEqual(created.Id, copy.Id);
        Assert.Equal(450m, copy.DayRate);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.DeleteAsync($"{RateCards}/{copy.Id}")).StatusCode);
    }

    [Fact]
    public async Task Sales_quotes_an_approved_enrollment_from_the_rate_card_and_revises_it()
    {
        var (admin, adminId) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        (await admin.PostAsJsonAsync(RateCards, Card())).EnsureSuccessStatusCode();

        var pending = await SubmittedAsync(sales);
        var tooEarly = await sales.PostAsJsonAsync(Quotations, Request(pending.Summary.Id, []));
        await EnrollmentsTests.AssertFieldAsync(tooEarly, "Lines");
        Assert.Equal(
            "quotations.enrollment_not_approved",
            await (await sales.PostAsJsonAsync(Quotations, Request(pending.Summary.Id, Fees()))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var enrollment = await ApprovedAsync(sales, operations, "Pay the advance before scheduling");
        var options = await (await sales.GetAsync($"{Quotations}/options")).ReadAsync<QuotationOptionsResponse>();
        Assert.DoesNotContain(options.Enrollments, e => e.EnrollmentId == pending.Summary.Id);
        var open = options.Enrollments.Single(e => e.EnrollmentId == enrollment.Summary.Id);
        Assert.True(open.HasRateCard);
        Assert.Equal("INR", open.Currency);
        Assert.Equal("Pay the advance before scheduling", open.Conditions);
        Assert.Equal(new QuotationTax("IntraState", 18m), open.Tax);
        // 320 workers fall in the band up to 500: two man-days and one night.
        Assert.Equal(
            [new FeeLineRequest("Audit man-days", 2, 21000), new FeeLineRequest("Travel", 1, 6500), new FeeLineRequest("Lodging", 1, 3200), new FeeLineRequest("Report fee", 1, 9000)],
            open.Fees);
        Assert.Equal(10m, options.DiscountLimitPercent);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Quotations, Request(enrollment.Summary.Id, open.Fees))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await sales.PostAsJsonAsync(Quotations, Request(enrollment.Summary.Id, open.Fees) with { ValidUntil = Today.AddDays(-1), DiscountPercent = 60 }),
            "ValidUntil", "DiscountPercent");
        await EnrollmentsTests.AssertFieldAsync(
            await sales.PostAsJsonAsync(Quotations, Request(enrollment.Summary.Id, open.Fees) with { DiscountPercent = 5 }), "DiscountReason");

        var draft = await (await sales.PostAsJsonAsync(
                Quotations, Request(enrollment.Summary.Id, open.Fees) with { DiscountPercent = 5, DiscountReason = "Second facility", Note = "Thank you" }))
            .ReadAsync<QuotationResponse>(HttpStatusCode.OK);
        Assert.Matches(@"^QT-\d{4}-\d{2}-\d{3}$", draft.Summary.Number);
        Assert.Equal("Draft", draft.Summary.Status);
        Assert.Equal(1, draft.Summary.Revision);
        Assert.Equal(new QuotationAmounts(60700, 3035, 57665, new QuotationTax("IntraState", 18), 10380, 68045), draft.Amounts);
        Assert.Equal("Thank you", draft.Note);
        Assert.Equal("NotNeeded", draft.DiscountApproval);
        Assert.Equal("Northloom Knits Private Limited", draft.Document.BillTo.Name);
        Assert.Equal("GSTIN", draft.Document.BillTo.TaxLabel);
        Assert.Equal("Place of supply: Tamil Nadu", draft.Document.Audit.SupplyLine);
        Assert.Equal("Pay the advance before scheduling", draft.Conditions);
        Assert.Equal(new QuotationRights(true, true, true, false, false, false, false), draft.Can);
        Assert.Equal(
            "quotations.already_exists",
            await (await sales.PostAsJsonAsync(Quotations, Request(enrollment.Summary.Id, open.Fees))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var linked = await (await sales.GetAsync($"{Api}/enrollments/{enrollment.Summary.Id}")).ReadAsync<EnrollmentResponse>();
        Assert.Equal(new EnrollmentQuotation(draft.Summary.Id, draft.Summary.Number, "Draft"), linked.Quotation);

        // A discount above the limit waits for an Admin.
        var url = $"{Quotations}/{draft.Summary.Id}";
        var steep = await (await sales.PutAsJsonAsync(url, Request(enrollment.Summary.Id, open.Fees) with { DiscountPercent = 15, DiscountReason = "Strategic account" }))
            .ReadAsync<QuotationResponse>();
        Assert.Equal("Needed", steep.DiscountApproval);
        Assert.True(steep.Summary.NeedsDiscountApproval);
        Assert.Single(steep.Revisions);
        var contact = Assert.Single(steep.Contacts);
        Assert.True(contact.HasEmail);
        var send = new SendQuotationRequest([contact.Id], "Email", "Please find our quotation.");
        Assert.Equal("quotations.needs_discount_approval", await (await sales.PostAsJsonAsync($"{url}/send", send)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"{url}/discount-approval", null)).StatusCode);
        var seenByAdmin = await (await admin.GetAsync(url)).ReadAsync<QuotationResponse>();
        Assert.Equal(new QuotationRights(false, false, false, true, false, false, false), seenByAdmin.Can);
        var approved = await (await admin.PostAsync($"{url}/discount-approval", null)).ReadAsync<QuotationResponse>();
        Assert.Equal("Approved", approved.DiscountApproval);
        Assert.Equal("quotations.no_approval_needed", await (await admin.PostAsync($"{url}/discount-approval", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsJsonAsync($"{url}/send", send with { ContactIds = [], Channel = "Fax" }), "ContactIds", "Channel");
        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsJsonAsync($"{url}/send", send with { ContactIds = [Guid.NewGuid()] }), "ContactIds");
        var sent = await (await sales.PostAsJsonAsync($"{url}/send", send)).ReadAsync<QuotationResponse>();
        Assert.Equal("Sent", sent.Summary.Status);
        Assert.Equal("Email", sent.SentChannel);
        Assert.Equal("Priya Raman", sent.SentTo);
        Assert.Equal(new QuotationRights(false, false, false, false, true, true, true), sent.Can);
        Assert.Equal("quotations.not_draft", await (await sales.PutAsJsonAsync(url, Request(enrollment.Summary.Id, open.Fees))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("quotations.delete_not_draft", await (await sales.DeleteAsync(url)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsJsonAsync($"{url}/revisions", Request(enrollment.Summary.Id, open.Fees)), "Note");
        var revised = await (await sales.PostAsJsonAsync($"{url}/revisions", Request(enrollment.Summary.Id, open.Fees.Take(2).ToArray()) with { Note = "Lodging and report fee removed" }))
            .ReadAsync<QuotationResponse>();
        Assert.Equal(2, revised.Summary.Revision);
        Assert.Equal("Negotiation", revised.Summary.Status);
        Assert.Equal(48500m, revised.Amounts.Net);
        Assert.Equal([2, 1], revised.Revisions.Select(r => r.Revision));
        Assert.Equal("Lodging and report fee removed", revised.Revisions[0].Note);
        Assert.NotNull(revised.Revisions[0].MadeBy);

        var row = (await (await sales.GetAsync(Quotations)).ReadAsync<QuotationListItem[]>()).Single(q => q.Id == draft.Summary.Id);
        Assert.Equal(57230m, row.Total);
        Assert.Equal("Northloom", row.CompanyName);
        Assert.Equal("Sedex SMETA", row.SchemeName);

        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsJsonAsync($"{url}/rejection", new ReasonRequest(" ")), "Reason");
        var rejected = await (await sales.PostAsJsonAsync($"{url}/rejection", new ReasonRequest("Chose another firm"))).ReadAsync<QuotationResponse>();
        Assert.Equal("Rejected", rejected.Summary.Status);
        Assert.Equal("Chose another firm", rejected.RejectedReason);
        Assert.Equal("quotations.not_open", await (await sales.PostAsJsonAsync($"{url}/rejection", new ReasonRequest("Again, no"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // A rejected quotation frees the enrollment for a new one, and a draft can be deleted.
        var second = await (await sales.PostAsJsonAsync(Quotations, Request(enrollment.Summary.Id, open.Fees))).ReadAsync<QuotationResponse>();
        Assert.NotEqual(draft.Summary.Number, second.Summary.Number);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"{Quotations}/{second.Summary.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await sales.DeleteAsync($"{Quotations}/{second.Summary.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sales.GetAsync($"{Quotations}/{second.Summary.Id}")).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var entries = await scope.ServiceProvider.GetRequiredService<SharedDbContext>().AuditEntries
            .Where(e => e.EntityId == draft.Summary.Id).ToListAsync();
        Assert.Contains(entries, e => e.Action == "Approve" && e.ActorId == adminId && e.Reason == "Strategic account");
        Assert.Contains(entries, e => e.Action == "Update" && e.Reason == "Lodging and report fee removed");
    }

    [Fact]
    public async Task A_client_signs_the_agreement_through_a_link_and_it_locks()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        (await admin.PostAsJsonAsync(RateCards, Card())).EnsureSuccessStatusCode();
        var quotation = await SentAsync(sales, operations);
        var accept = $"{Quotations}/{quotation.Summary.Id}/agreement";

        await EnrollmentsTests.AssertFieldAsync(
            await sales.PostAsync(accept, Acceptance("Fax", " ", Today.AddDays(1), 150)), "method", "signatoryName", "date", "advancePercent");
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsync(accept, Acceptance("ESignature", "Priya Raman", Today, 50))).StatusCode);
        var agreement = await (await sales.PostAsync(accept, Acceptance("ESignature", "Priya Raman", Today, 50))).ReadAsync<AgreementResponse>();

        Assert.Matches(@"^AGR-\d{4}-\d{2}-\d{3}$", agreement.Summary.Number);
        Assert.Equal("AwaitingClient", agreement.Summary.Status);
        Assert.Equal(quotation.Amounts.Total, agreement.Summary.Value);
        Assert.Equal(50, agreement.AdvancePercent);
        Assert.Equal(2m, agreement.Terms.ManDays);
        Assert.Equal("Northloom Knits Private Limited", agreement.Terms.ClientLegalName);
        Assert.Equal("Sedex SMETA", agreement.Terms.Parties.Audit.SchemeName);
        Assert.True(agreement.CanSign);
        var firstToken = Assert.IsType<string>(agreement.ClientLinkToken);
        Assert.Equal("agreements.already_exists", await (await sales.PostAsync(accept, Acceptance("ESignature", "Priya Raman", Today, 50))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var waiting = await (await sales.GetAsync($"{Quotations}/{quotation.Summary.Id}")).ReadAsync<QuotationResponse>();
        Assert.Equal("Sent", waiting.Summary.Status);
        Assert.Equal(new QuotationAgreementLink(agreement.Summary.Id, agreement.Summary.Number, "AwaitingClient"), waiting.Agreement);
        Assert.False(waiting.Can.Accept);
        Assert.Null((await (await sales.GetAsync($"{Agreements}/{agreement.Summary.Id}")).ReadAsync<AgreementResponse>()).ClientLinkToken);

        // A new link replaces the first one.
        var token = (await (await sales.PostAsync($"{Agreements}/{agreement.Summary.Id}/link", null)).ReadAsync<AgreementResponse>()).ClientLinkToken!;
        var client = factory.CreateClient();
        Assert.Equal("agreement_links.not_found", await (await client.GetAsync(Link(firstToken))).ReadProblemCodeAsync(HttpStatusCode.NotFound));
        var shown = await (await client.GetAsync(Link(token))).ReadAsync<ClientAgreementResponse>();
        Assert.Equal(agreement.Summary.Number, shown.Number);
        Assert.Equal("AwaitingClient", shown.Status);
        Assert.Equal(quotation.Amounts.Net, shown.Terms.NetAmount);

        await EnrollmentsTests.AssertFieldAsync(await client.PostAsJsonAsync(Link(token), new ClientSignatureRequest("PR", false)), "FullName", "HasAuthority");
        var signed = await (await client.PostAsJsonAsync(Link(token), new ClientSignatureRequest("Priya Raman", true))).ReadAsync<ClientAgreementResponse>();
        Assert.Equal("Signed", signed.Status);
        Assert.Equal(Today, signed.SignedOn);
        Assert.Equal("Priya Raman", signed.SignedByName);
        Assert.Equal("agreements.not_awaiting", await (await client.PostAsJsonAsync(Link(token), new ClientSignatureRequest("Priya Raman", true))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("Signed", (await (await client.GetAsync(Link(token))).ReadAsync<ClientAgreementResponse>()).Status);

        var accepted = await (await sales.GetAsync($"{Quotations}/{quotation.Summary.Id}")).ReadAsync<QuotationResponse>();
        Assert.Equal("Accepted", accepted.Summary.Status);
        Assert.Equal(new QuotationRights(false, false, false, false, false, false, false), accepted.Can);
        Assert.Equal(
            "quotations.not_open",
            await (await sales.PostAsJsonAsync($"{Quotations}/{quotation.Summary.Id}/revisions", Request(quotation.Summary.EnrollmentId, Fees()) with { Note = "Late change" }))
                .ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("agreements.not_awaiting", await (await sales.PostAsync($"{Agreements}/{agreement.Summary.Id}/link", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var row = (await (await operations.GetAsync(Agreements)).ReadAsync<AgreementListItem[]>()).Single(a => a.Id == agreement.Summary.Id);
        Assert.Equal("Signed", row.Status);
        Assert.Equal(quotation.Summary.Number, row.QuotationNumber);
    }

    [Fact]
    public async Task A_signed_copy_locks_the_agreement_and_a_revision_withdraws_an_unsigned_one()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        (await admin.PostAsJsonAsync(RateCards, Card())).EnsureSuccessStatusCode();

        // Signed on paper from the start.
        var paper = await SentAsync(sales, operations);
        var accept = $"{Quotations}/{paper.Summary.Id}/agreement";
        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsync(accept, Acceptance("SignedCopy", "Priya Raman", Today, 100)), "file");
        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsync(accept, Acceptance("SignedCopy", "Priya Raman", Today, 100, "signed.exe")), "file");
        var signed = await (await sales.PostAsync(accept, Acceptance("SignedCopy", "Priya Raman", Today.AddDays(-1), 100, "signed.pdf"))).ReadAsync<AgreementResponse>();
        Assert.Equal("Signed", signed.Summary.Status);
        Assert.Equal(Today.AddDays(-1), signed.Summary.SignedOn);
        Assert.Equal("signed.pdf", signed.SignedFileName);
        Assert.Null(signed.ClientLinkToken);
        Assert.False(signed.CanSign);
        var copy = await admin.GetAsync($"{Agreements}/{signed.Summary.Id}/file");
        Assert.Equal("application/pdf", copy.Content.Headers.ContentType?.MediaType);
        Assert.Equal("%PDF-test", await copy.Content.ReadAsStringAsync());
        Assert.Equal("Accepted", (await (await sales.GetAsync($"{Quotations}/{paper.Summary.Id}")).ReadAsync<QuotationResponse>()).Summary.Status);

        // Waiting for an e-signature, then revised: the agreement is withdrawn and its link closes.
        var online = await SentAsync(sales, operations);
        var first = await (await sales.PostAsync($"{Quotations}/{online.Summary.Id}/agreement", Acceptance("ESignature", "Priya Raman", Today, 100)))
            .ReadAsync<AgreementResponse>();
        (await sales.PostAsJsonAsync($"{Quotations}/{online.Summary.Id}/revisions", Request(online.Summary.EnrollmentId, Fees()) with { Note = "Travel reduced" }))
            .EnsureSuccessStatusCode();
        Assert.Equal("Withdrawn", (await (await sales.GetAsync($"{Agreements}/{first.Summary.Id}")).ReadAsync<AgreementResponse>()).Summary.Status);
        var client = factory.CreateClient();
        Assert.Equal("agreement_links.withdrawn", await (await client.GetAsync(Link(first.ClientLinkToken!))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var reopened = await (await sales.GetAsync($"{Quotations}/{online.Summary.Id}")).ReadAsync<QuotationResponse>();
        Assert.Null(reopened.Agreement);
        Assert.True(reopened.Can.Accept);

        // A second agreement, signed on paper after all.
        var second = await (await sales.PostAsync($"{Quotations}/{online.Summary.Id}/agreement", Acceptance("ESignature", "Priya Raman", Today, 100)))
            .ReadAsync<AgreementResponse>();
        Assert.NotEqual(first.Summary.Number, second.Summary.Number);
        var record = $"{Agreements}/{second.Summary.Id}/signature";
        await EnrollmentsTests.AssertFieldAsync(await sales.PostAsync(record, Acceptance(null, null, Today.AddDays(2), null)), "date", "file");
        var recorded = await (await sales.PostAsync(record, Acceptance(null, null, Today, null, "scan.png"))).ReadAsync<AgreementResponse>();
        Assert.Equal("Signed", recorded.Summary.Status);
        Assert.Equal("scan.png", recorded.SignedFileName);
        Assert.Equal("agreements.not_awaiting", await (await sales.PostAsync(record, Acceptance(null, null, Today, null, "scan.png"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("Accepted", (await (await sales.GetAsync($"{Quotations}/{online.Summary.Id}")).ReadAsync<QuotationResponse>()).Summary.Status);
    }

    [Fact]
    public async Task Quotations_are_closed_to_roles_without_the_permission()
    {
        var (auditor, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Quotations)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Agreements)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Quotations)).StatusCode);
        Assert.Equal(
            "agreement_links.not_found",
            await (await factory.CreateClient().GetAsync(Link("not-a-real-link"))).ReadProblemCodeAsync(HttpStatusCode.NotFound));
    }

    internal static string Link(string token) => $"{Api}/public/agreement-links/{token}";

    internal static RateCardRequest Card() => new(
        "SMETA", "India", 21000, 9000, 3200, 0, Today.AddMonths(-1), Today.AddMonths(6),
        [new SizeBandRequest(200, 1), new SizeBandRequest(500, 2), new SizeBandRequest(1000, 3), new SizeBandRequest(99999, 4)]);

    private static FeeLineRequest[] Fees() =>
    [
        new("Audit man-days", 2, 21000), new("Travel", 1, 6500), new("Lodging", 1, 3200), new("Report fee", 1, 9000),
    ];

    private static QuotationRequest Request(Guid enrollmentId, IReadOnlyList<FeeLineRequest> lines) =>
        new(enrollmentId, Today, Today.AddDays(30), lines, 0, null, null);

    private static async Task<EnrollmentResponse> SubmittedAsync(HttpClient sales) =>
        await (await sales.PostAsync($"{Api}/enrollments", EnrollmentsTests.Form(EnrollmentsTests.NewClientApplication()))).ReadAsync<EnrollmentResponse>();

    /// <summary>An enrollment whose research ended in Go, or Go with conditions when conditions are given.</summary>
    private static async Task<EnrollmentResponse> ApprovedAsync(HttpClient sales, HttpClient operations, string? conditions = null)
    {
        var enrollment = await SubmittedAsync(sales);
        var file = await (await operations.PostAsync($"{Api}/enrollments/{enrollment.Summary.Id}/research", null)).ReadAsync<ResearchResponse>();
        foreach (var category in Categories)
        {
            var check = new MultipartFormDataContent
            {
                { new StringContent("Register"), "source" },
                { new StringContent(Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), "checkedOn" },
                { new StringContent("None"), "severity" },
                { new StringContent("Nothing found"), "finding" },
            };
            (await operations.PutAsync($"{Api}/research/{file.Summary.Id}/checks/{category}", check)).EnsureSuccessStatusCode();
        }

        (await operations.PostAsJsonAsync(
            $"{Api}/research/{file.Summary.Id}/decision",
            new ResearchDecisionRequest(conditions is null ? "Go" : "GoWithConditions", conditions, null))).EnsureSuccessStatusCode();
        return enrollment;
    }

    internal static async Task<QuotationResponse> SentAsync(HttpClient sales, HttpClient operations)
    {
        var enrollment = await ApprovedAsync(sales, operations);
        var draft = await (await sales.PostAsJsonAsync(Quotations, Request(enrollment.Summary.Id, Fees()))).ReadAsync<QuotationResponse>();
        return await (await sales.PostAsJsonAsync(
                $"{Quotations}/{draft.Summary.Id}/send", new SendQuotationRequest([draft.Contacts[0].Id], "WhatsApp", null)))
            .ReadAsync<QuotationResponse>();
    }

    internal static MultipartFormDataContent Acceptance(string? method, string? signatory, DateOnly date, int? advance, string? fileName = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), "date" },
        };
        if (method is not null)
        {
            form.Add(new StringContent(method), "method");
        }

        if (signatory is not null)
        {
            form.Add(new StringContent(signatory), "signatoryName");
        }

        if (advance is not null)
        {
            form.Add(new StringContent(advance.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)), "advancePercent");
        }

        if (fileName is not null)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
        }

        return form;
    }
}
