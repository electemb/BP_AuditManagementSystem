using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crm.Clients.Contracts;
using Crm.Clients.Infrastructure.Persistence;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class EnrollmentsTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5));
    private const string Enrollments = $"{Api}/enrollments";

    [Fact]
    public async Task Converting_a_lead_saves_the_client_facility_people_documents_and_consent_together()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var lead = await (await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId))).ReadAsync<LeadResponse>();
        var application = NewClientApplication() with
        {
            LeadId = lead.Id,
            // The lead's contact comes back masked; the stored number and address must be kept.
            Contacts = [new ContactRequest("Priya Raman", "Facility head", lead.Phone, lead.Email, true)],
            Documents = [new ApplicationDocument("PAN", "aabcn4821k", Today.AddYears(2), "doc0"), new ApplicationDocument("Incorporation certificate", null, null, null)],
        };

        var created = await (await sales.PostAsync(Enrollments, Form(application, ("doc0", "pan.pdf")))).ReadAsync<EnrollmentResponse>();

        Assert.Matches($"^ENR-{Today.Year}-\\d{{4}}$", created.Summary.Number);
        Assert.Equal("Submitted", created.Summary.Status);
        Assert.Equal(Today, created.Summary.SubmittedOn);
        Assert.Equal("Lead", created.Summary.Source);
        Assert.Equal(salesId, created.Summary.OwnerId);
        Assert.Equal(created.Summary.CompanyId, created.Summary.PayingCompanyId);
        Assert.Equal("Sedex SMETA", created.Summary.SchemeName);
        Assert.Equal(320, created.Workers);
        Assert.Equal("XXXXXX821K", Assert.Single(created.KycDocuments).Number);
        Assert.Equal(["AuditServices", "Marketing"], created.Consents.Select(c => c.Purpose).Order());
        Assert.All(created.Consents, c => Assert.Equal("Signed form", c.Channel));

        var company = await (await sales.GetAsync($"{Api}/companies/{created.Summary.CompanyId}")).ReadAsync<CompanyResponse>();
        Assert.Equal("Factory", company.Relationship);
        Assert.Equal("Tiruppur", company.City);
        Assert.Equal(salesId, company.OwnerId);
        var contact = Assert.Single(company.Contacts);
        var phone = await (await sales.PostAsJsonAsync(
                $"{Api}/companies/{company.Id}/contacts/{contact.Id}/reveal", new RevealRequest("phone", "Checking")))
            .ReadAsync<RevealResponse>();
        Assert.Equal("+91 98765 43210", phone.Value);
        Assert.Equal(created.Summary.FacilityId, Assert.Single(company.Facilities).Id);

        var converted = await (await sales.GetAsync($"{Api}/leads/{lead.Id}")).ReadAsync<LeadResponse>();
        Assert.Equal("Converted", converted.Stage);
        Assert.Null(converted.NextFollowUpOn);

        var again = await sales.PostAsync(Enrollments, Form(NewClientApplication() with { LeadId = lead.Id }));
        Assert.Equal("leads.already_converted", await again.ReadProblemCodeAsync(HttpStatusCode.Conflict));

        await using var scope = factory.Services.CreateAsyncScope();
        var entry = await scope.ServiceProvider.GetRequiredService<SharedDbContext>().AuditEntries
            .SingleAsync(e => e.EntityId == created.Summary.Id && e.Action == "Create");
        Assert.Equal(salesId, entry.ActorId);
        var consent = await scope.ServiceProvider.GetRequiredService<ClientsDbContext>().Consents
            .FirstAsync(c => c.EnrollmentId == created.Summary.Id);
        Assert.Equal(salesId, consent.RecordedBy);
        Assert.Equal("v2.1", consent.NoticeVersion);
    }

    [Fact]
    public async Task An_application_with_a_mistake_saves_nothing()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var good = NewClientApplication();
        var taxId = good.Company!.TaxId!;

        var noConsent = await sales.PostAsync(Enrollments, Form(good with { Consent = good.Consent! with { AuditServices = false } }));
        await AssertFieldAsync(noConsent, "Consent.AuditServices");

        var incomplete = await sales.PostAsync(Enrollments, Form(good with
        {
            Company = good.Company with { LegalName = " ", TaxId = "123" },
            Facility = good.Facility! with { Workers = 0 },
            Contacts = [new ContactRequest("Priya Raman", "Facility head", "12", "not-an-email", true)],
            SchemeCode = null,
        }));
        await AssertFieldAsync(incomplete, "Company.LegalName", "Company.TaxId", "Facility.Workers", "Contacts[0].Phone", "Contacts[0].Email", "SchemeCode");

        var badPan = await sales.PostAsync(
            Enrollments, Form(good with { Documents = [new ApplicationDocument("PAN", "12345", null, "doc0")] }, ("doc0", "pan.pdf")));
        await AssertFieldAsync(badPan, "Documents[0].number");

        var noFile = await sales.PostAsync(Enrollments, Form(good with { Documents = [new ApplicationDocument("PAN", "AABCN4821K", null, "doc0")] }));
        await AssertFieldAsync(noFile, "Documents[0].File");

        var draftScheme = await sales.PostAsync(Enrollments, Form(good with { SchemeCode = "SLCP" }));
        Assert.Equal("enrollments.scheme_unknown", await draftScheme.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var european = await sales.PostAsync(Enrollments, Form(good with { Company = good.Company with { Country = "Sweden", State = null } }));
        await AssertFieldAsync(european, "Company.EuTransferAllowed");

        var companies = await (await sales.GetAsync($"{Api}/companies")).ReadAsync<CompanyListItem[]>();
        Assert.DoesNotContain(companies, c => c.TaxId == taxId);

        // The same GSTIN a second time is offered as a facility of the first company, not a new company.
        var first = await (await sales.PostAsync(Enrollments, Form(good))).ReadAsync<EnrollmentResponse>();
        var sameGstin = await sales.PostAsync(Enrollments, Form(NewClientApplication() with { Company = good.Company }));
        Assert.Equal("companies.tax_id_taken", await sameGstin.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var sedexId = good.Facility!.PortalIds![0].Value;
        var samePortalId = await sales.PostAsync(Enrollments, Form(NewClientApplication() with
        {
            Facility = NewFacility() with { PortalIds = [new PortalIdValue("SMETA", sedexId)] },
        }));
        Assert.Equal("facilities.portal_id_taken", await samePortalId.ReadProblemCodeAsync(HttpStatusCode.BadRequest));
        Assert.Equal(salesId, first.Summary.OwnerId);
    }

    [Fact]
    public async Task An_existing_client_enrolls_a_facility_once_per_scheme_and_a_brand_may_pay()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var first = await (await sales.PostAsync(Enrollments, Form(NewClientApplication()))).ReadAsync<EnrollmentResponse>();
        var brand = await (await sales.PostAsJsonAsync($"{Api}/companies", new CompanyRequest(
                "Nordvik Retail AB", "Nordvik", "Brand", "Sweden", null, "Stockholm", $"SE{Random.Shared.Next(100000, 999999)}", null,
                salesId, "Active", "EuropeanUnion", true)))
            .ReadAsync<CompanyResponse>();
        var existing = new EnrollmentApplicationRequest(
            null, first.Summary.CompanyId, null, first.Summary.FacilityId, null,
            new ConsentInput("Priya Raman", "Email", true, true, false), [], brand.Id, [], "HIGG", Today.AddDays(30), Today.AddDays(60),
            Today.AddYears(-1), "Two shifts");

        var sameScheme = await sales.PostAsync(Enrollments, Form(existing with { SchemeCode = "SMETA" }));
        Assert.Equal("enrollments.already_open", await sameScheme.ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var wrongPeriod = await sales.PostAsync(Enrollments, Form(existing with { PreferredTo = Today }));
        await AssertFieldAsync(wrongPeriod, "PreferredTo");

        var futureAudit = await sales.PostAsync(Enrollments, Form(existing with { LastAuditOn = Today.AddDays(1) }));
        Assert.Equal("enrollments.last_audit_in_future", await futureAudit.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var payerIsFactory = await sales.PostAsync(Enrollments, Form(existing with { PayingCompanyId = Guid.NewGuid() }));
        Assert.Equal("enrollments.payer_invalid", await payerIsFactory.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var second = await (await sales.PostAsync(Enrollments, Form(existing))).ReadAsync<EnrollmentResponse>();
        Assert.Equal("ExistingClient", second.Summary.Source);
        Assert.Equal("Nordvik Retail AB", second.PayingCompanyName);
        Assert.Equal(Today.AddDays(30), second.PreferredFrom);
        Assert.Equal("Two shifts", second.Summary.ScopeNotes);
        Assert.Contains(second.Consents, c => c.Purpose == "ShareReportWithBrand" && c.Channel == "Email");
        Assert.NotEqual(first.Summary.Number, second.Summary.Number);

        var forClient = await (await sales.GetAsync($"{Enrollments}?companyId={first.Summary.CompanyId}")).ReadAsync<EnrollmentListItem[]>();
        Assert.Equal([second.Summary.Id, first.Summary.Id], forClient.Select(e => e.Id));
        var forBrand = await (await sales.GetAsync($"{Enrollments}?companyId={brand.Id}")).ReadAsync<EnrollmentListItem[]>();
        Assert.Equal(second.Summary.Id, Assert.Single(forBrand).Id);

        // What an enrollment depends on cannot be deleted from under it.
        var facility = await sales.DeleteAsync($"{Api}/facilities/{first.Summary.FacilityId}");
        Assert.Equal("facilities.in_use", await facility.ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var payer = await sales.DeleteAsync($"{Api}/companies/{brand.Id}");
        Assert.Equal("companies.in_use", await payer.ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_draft_is_submitted_held_resumed_edited_and_deleted()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var lead = await (await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId))).ReadAsync<LeadResponse>();
        var draft = await (await sales.PostAsync(Enrollments, Form(NewClientApplication() with { LeadId = lead.Id, SaveAsDraft = true })))
            .ReadAsync<EnrollmentResponse>();
        var url = $"{Enrollments}/{draft.Summary.Id}";
        Assert.Equal("Draft", draft.Summary.Status);
        Assert.Null(draft.Summary.SubmittedOn);

        var resumeTooSoon = await sales.PostAsync($"{url}/resume", null);
        Assert.Equal("enrollments.not_on_hold", await resumeTooSoon.ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var submitted = await (await sales.PostAsync($"{url}/submit", null)).ReadAsync<EnrollmentResponse>();
        Assert.Equal("Submitted", submitted.Summary.Status);
        Assert.Equal(Today, submitted.Summary.SubmittedOn);
        Assert.Equal("enrollments.not_draft", await (await sales.PostAsync($"{url}/submit", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        Assert.Equal(HttpStatusCode.BadRequest, (await sales.PostAsJsonAsync($"{url}/hold", new ReasonRequest(" "))).StatusCode);
        var held = await (await sales.PostAsJsonAsync($"{url}/hold", new ReasonRequest("Waiting for the permit"))).ReadAsync<EnrollmentResponse>();
        Assert.Equal("OnHold", held.Summary.Status);
        Assert.Equal("Waiting for the permit", held.HoldReason);
        Assert.False(held.Summary.CanBePutOnHold);

        var resumed = await (await sales.PostAsync($"{url}/resume", null)).ReadAsync<EnrollmentResponse>();
        Assert.Equal("Submitted", resumed.Summary.Status);
        Assert.Null(resumed.HoldReason);

        var edit = new EnrollmentUpdateRequest(
            draft.Summary.FacilityId, "higg", draft.Summary.CompanyId, salesId, "ExistingClient", "Night shift too");
        var wrongFacility = await sales.PutAsJsonAsync(url, edit with { FacilityId = Guid.NewGuid() });
        Assert.Equal("enrollments.facility_invalid", await wrongFacility.ReadProblemCodeAsync(HttpStatusCode.BadRequest));
        var edited = await (await sales.PutAsJsonAsync(url, edit)).ReadAsync<EnrollmentResponse>();
        Assert.Equal("HIGG", edited.Summary.SchemeCode);
        Assert.Equal("Higg FEM", edited.Summary.SchemeName);
        Assert.Equal("Night shift too", edited.Summary.ScopeNotes);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var history = await scope.ServiceProvider.GetRequiredService<ClientsDbContext>().Enrollments
                .Where(e => e.Id == draft.Summary.Id).SelectMany(e => e.History).OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
                .Select(h => h.To.ToString()).ToListAsync();
            Assert.Equal(["Draft", "Submitted", "OnHold", "Submitted"], history);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await sales.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sales.GetAsync(url)).StatusCode);
        var reopened = await (await sales.GetAsync($"{Api}/leads/{lead.Id}")).ReadAsync<LeadResponse>();
        Assert.Equal("Qualified", reopened.Stage);
    }

    [Fact]
    public async Task Operations_reads_enrollments_but_does_not_create_or_change_them()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var enrollment = await (await sales.PostAsync(Enrollments, Form(NewClientApplication()))).ReadAsync<EnrollmentResponse>();

        Assert.Equal(HttpStatusCode.OK, (await operations.GetAsync($"{Enrollments}/{enrollment.Summary.Id}")).StatusCode);
        Assert.Contains(await (await operations.GetAsync(Enrollments)).ReadAsync<EnrollmentListItem[]>(), e => e.Id == enrollment.Summary.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsync(Enrollments, Form(NewClientApplication()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{Enrollments}/{enrollment.Summary.Id}/hold", new ReasonRequest("No"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.DeleteAsync($"{Enrollments}/{enrollment.Summary.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await operations.PostAsJsonAsync($"{Api}/enrollment-links", new CreateEnrollmentLinkRequest("Priya", "p@x.example", "SMETA", 7))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Enrollments)).StatusCode);
    }

    [Fact]
    public async Task A_client_sends_their_own_enrollment_from_a_link_that_works_once()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var client = factory.CreateClient();

        var badDays = await sales.PostAsJsonAsync($"{Api}/enrollment-links", new CreateEnrollmentLinkRequest("Priya Raman", "priya@northloom.example", "SMETA", 5));
        await AssertFieldAsync(badDays, "ExpiresInDays");
        var link = await (await sales.PostAsJsonAsync(
                $"{Api}/enrollment-links", new CreateEnrollmentLinkRequest("Priya Raman", "priya@northloom.example", "smeta", 7)))
            .ReadAsync<EnrollmentLinkResponse>();
        var url = $"{Api}/public/enrollment-links/{link.Token}";

        Assert.Equal("enrollment_links.not_found", await (await client.GetAsync($"{Api}/public/enrollment-links/made-up")).ReadProblemCodeAsync(HttpStatusCode.NotFound));
        var form = await (await client.GetAsync(url)).ReadAsync<ClientEnrollmentFormResponse>();
        Assert.Equal("Priya Raman", form.ContactName);
        Assert.Equal("SMETA", form.SchemeCode);
        Assert.DoesNotContain(form.Schemes, s => !s.IsLive);

        var request = new ClientApplicationRequest(
            true, true, false, "Priya Raman", "Facility head", "+91 98765 43210", "priya@northloom.example",
            "Northloom Knits Private Limited", null, "India", "Tamil Nadu", Gstin(), NewFacility() with { PortalIds = null },
            [new ApplicationDocument("PAN", "AABCN4821K", null, "doc0")], "SMETA", "Nordvik", Today.AddDays(45), "Two buildings");

        var noConsent = await client.PostAsync(url, Form(request with { ConsentAuditServices = false }, ("doc0", "pan.pdf")));
        await AssertFieldAsync(noConsent, "Consent.AuditServices");
        var european = await client.PostAsync(url, Form(request with { Country = "Germany" }, ("doc0", "pan.pdf")));
        Assert.Equal("enrollment_links.country_not_served", await european.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var receipt = await (await client.PostAsync(url, Form(request, ("doc0", "pan.pdf")))).ReadAsync<ClientApplicationReceipt>();
        Assert.StartsWith("ENR-", receipt.Number);

        Assert.Equal("enrollment_links.used", await (await client.GetAsync(url)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var twice = await client.PostAsync(url, Form(request with { TaxId = Gstin() }));
        Assert.Equal("enrollment_links.used", await twice.ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var enrollment = (await (await sales.GetAsync(Enrollments)).ReadAsync<EnrollmentListItem[]>()).Single(e => e.Number == receipt.Number);
        Assert.Equal("ClientLink", enrollment.Source);
        Assert.Equal("Submitted", enrollment.Status);
        Assert.Equal(salesId, enrollment.OwnerId);
        var detail = await (await sales.GetAsync($"{Enrollments}/{enrollment.Id}")).ReadAsync<EnrollmentResponse>();
        Assert.Equal("Nordvik", detail.BuyerName);
        Assert.Equal(Today.AddDays(45), detail.ReportNeededBy);
        Assert.Equal("Two buildings", detail.Summary.ScopeNotes);
        Assert.Single(detail.KycDocuments);
        Assert.Equal(["AuditServices", "ShareReportWithBrand"], detail.Consents.Select(c => c.Purpose).Order());
        Assert.All(detail.Consents, c => Assert.Equal("Client link", c.Channel));

        await using var scope = factory.Services.CreateAsyncScope();
        var consent = await scope.ServiceProvider.GetRequiredService<ClientsDbContext>().Consents.FirstAsync(c => c.EnrollmentId == enrollment.Id);
        Assert.Null(consent.RecordedBy);

        // A second link for a company we already know adds a facility to it.
        var second = await (await sales.PostAsJsonAsync(
                $"{Api}/enrollment-links", new CreateEnrollmentLinkRequest("Priya Raman", "priya@northloom.example", "HIGG", 3)))
            .ReadAsync<EnrollmentLinkResponse>();
        var another = await (await client.PostAsync(
                $"{Api}/public/enrollment-links/{second.Token}",
                Form(request with { Facility = NewFacility() with { Name = "Unit 2", PortalIds = null }, Documents = [], SchemeCode = "HIGG" })))
            .ReadAsync<ClientApplicationReceipt>();
        var added = (await (await sales.GetAsync(Enrollments)).ReadAsync<EnrollmentListItem[]>()).Single(e => e.Number == another.Number);
        Assert.Equal(enrollment.CompanyId, added.CompanyId);
        Assert.Equal("Unit 2", added.FacilityName);
    }

    private static LeadRequest NewLead(Guid? ownerId) => new(
        "Northloom Knits", "SMETA", "Referral", "India", "Tiruppur", 320, 185000m, "Priya Raman", "Facility head",
        "+91 98765 43210", "priya@northloom.example", true, ownerId, "Qualified", null, Today.AddDays(2), null);

    private static FacilityRequest NewFacility() => new(
        Guid.Empty, "Unit 1", "Knitwear", "T-shirts", 320, ["Knitting", "Dyeing"], true, "12 Mill Road", "Tiruppur", "641604",
        11.1085, 77.3411, [new PortalIdValue("SMETA", $"ZS{Random.Shared.Next(100000000, 999999999)}")], null);

    /// <summary>A new client with a new facility. The server fills in the relationship, status, region and owner.</summary>
    internal static EnrollmentApplicationRequest NewClientApplication() => new(
        null, null,
        new CompanyRequest("Northloom Knits Private Limited", "Northloom", string.Empty, "India", "Tamil Nadu", null, Gstin(), null, null, string.Empty, string.Empty, false),
        null, NewFacility(),
        new ConsentInput("Priya Raman", "Signed form", true, false, true),
        [new ContactRequest("Priya Raman", "Facility head", "+91 98765 43210", "priya@northloom.example", true)],
        null, [], "SMETA", null, null, null, null);

    private static string Gstin() =>
        $"33AAB{(char)('A' + Random.Shared.Next(26))}{(char)('A' + Random.Shared.Next(26))}{Random.Shared.Next(1000, 9999)}K1Z{Random.Shared.Next(0, 9)}";

    internal static MultipartFormDataContent Form(object payload, params (string Key, string FileName)[] files)
    {
        var form = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(payload, JsonSerializerOptions.Web)), "payload" } };
        foreach (var (key, fileName) in files)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, key, fileName);
        }

        return form;
    }

    internal static async Task AssertFieldAsync(HttpResponseMessage response, params string[] fields)
    {
        var problem = await response.ReadAsync<JsonElement>(HttpStatusCode.BadRequest);
        Assert.True(problem.TryGetProperty("errors", out var errors), $"No field errors: {problem}");
        Assert.All(fields, field => Assert.True(errors.TryGetProperty(field, out _), $"No error for {field}: {problem}"));
    }
}
