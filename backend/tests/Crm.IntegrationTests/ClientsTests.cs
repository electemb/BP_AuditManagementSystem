using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ClientsTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5));

    [Fact]
    public async Task A_lead_is_created_with_consent_masked_and_revealed_only_to_its_owner_with_a_reason()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var (otherSales, _) = await factory.SignedInAsync(RoleNames.Sales);

        var withoutConsent = await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId) with { Consent = false });
        Assert.Equal("request.invalid", await ReadValidationAsync(withoutConsent, "Consent"));

        var pastFollowUp = await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId) with { NextFollowUpOn = Today.AddDays(-1) });
        Assert.Equal("leads.follow_up_in_past", await pastFollowUp.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var lead = await (await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId))).ReadAsync<LeadResponse>();
        Assert.Equal("+91 98XXXXXX10", lead.Phone);
        Assert.Equal("prXXXX@northloom.example", lead.Email);
        Assert.True(lead.CanUnmask);
        Assert.Equal("v2.1", lead.ConsentNoticeVersion);

        var noReason = await sales.PostAsJsonAsync($"{Api}/leads/{lead.Id}/reveal", new RevealRequest("phone", " "));
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var notOwner = await otherSales.PostAsJsonAsync($"{Api}/leads/{lead.Id}/reveal", new RevealRequest("phone", "Calling back"));
        Assert.Equal("clients.unmask_not_allowed", await notOwner.ReadProblemCodeAsync(HttpStatusCode.Forbidden));

        var revealed = await (await sales.PostAsJsonAsync($"{Api}/leads/{lead.Id}/reveal", new RevealRequest("phone", "Calling back")))
            .ReadAsync<RevealResponse>();
        Assert.Equal("+91 98765 43210", revealed.Value);

        await using var scope = factory.Services.CreateAsyncScope();
        var entry = await scope.ServiceProvider.GetRequiredService<SharedDbContext>().AuditEntries
            .SingleAsync(e => e.EntityId == lead.Id && e.Action == "Reveal");
        Assert.Equal("Calling back", entry.Reason);
        Assert.Equal(salesId, entry.ActorId);
    }

    [Fact]
    public async Task Editing_a_lead_with_the_masked_phone_keeps_the_stored_number()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var lead = await (await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId))).ReadAsync<LeadResponse>();

        var edit = NewLead(salesId) with { BusinessName = "Northloom Exports", Phone = lead.Phone, Email = lead.Email };
        var saved = await (await sales.PutAsJsonAsync($"{Api}/leads/{lead.Id}", edit)).ReadAsync<LeadResponse>();
        Assert.Equal("Northloom Exports", saved.BusinessName);

        var revealed = await (await sales.PostAsJsonAsync($"{Api}/leads/{lead.Id}/reveal", new RevealRequest("phone", "Check")))
            .ReadAsync<RevealResponse>();
        Assert.Equal("+91 98765 43210", revealed.Value);

        var madeUpMask = await sales.PutAsJsonAsync($"{Api}/leads/{lead.Id}", edit with { Phone = "+91 11XXXXXX22" });
        Assert.Equal(HttpStatusCode.BadRequest, madeUpMask.StatusCode);
    }

    [Fact]
    public async Task Logging_an_activity_moves_the_stage_and_a_lost_lead_drops_its_follow_up()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var lead = await (await sales.PostAsJsonAsync($"{Api}/leads", NewLead(salesId))).ReadAsync<LeadResponse>();

        var future = await sales.PostAsJsonAsync(
            $"{Api}/leads/{lead.Id}/activities", new LogActivityRequest("Call", Today.AddDays(3), "Spoke", null, null));
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);

        var logged = await (await sales.PostAsJsonAsync(
                $"{Api}/leads/{lead.Id}/activities",
                new LogActivityRequest("Call", Today, "Spoke to the facility head.", Today.AddDays(5), "Contacted")))
            .ReadAsync<LeadResponse>();
        Assert.Equal("Contacted", logged.Stage);
        Assert.Equal(Today.AddDays(5), logged.NextFollowUpOn);
        Assert.Equal("Spoke to the facility head.", Assert.Single(logged.Activities!).Summary);

        var converted = await sales.PostAsJsonAsync($"{Api}/leads/{lead.Id}/stage", new MoveLeadRequest("Converted", null));
        Assert.Equal("leads.convert_needs_enrollment", await converted.ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var lost = await (await sales.PostAsJsonAsync($"{Api}/leads/{lead.Id}/stage", new MoveLeadRequest("Lost", null)))
            .ReadAsync<LeadResponse>();
        Assert.Equal("No reply", lost.LostReason);
        Assert.Null(lost.NextFollowUpOn);

        Assert.Equal(HttpStatusCode.NoContent, (await sales.DeleteAsync($"{Api}/leads/{lead.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sales.GetAsync($"{Api}/leads/{lead.Id}")).StatusCode);
    }

    [Fact]
    public async Task Roles_get_what_the_matrix_gives_them()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (admin, adminId) = await factory.SignedInAsync(RoleNames.Admin);

        Assert.Equal(HttpStatusCode.OK, (await operations.GetAsync($"{Api}/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{Api}/leads", NewLead(null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync($"{Api}/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await finance.GetAsync($"{Api}/companies")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsJsonAsync($"{Api}/companies", NewCompany())).StatusCode);

        // An administrator reads leads, and changes companies but does not add them.
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{Api}/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{Api}/leads", NewLead(adminId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{Api}/companies", NewCompany())).StatusCode);

        var options = await (await admin.GetAsync($"{Api}/clients/options")).ReadAsync<ClientOptionsResponse>();
        Assert.Contains(options.Owners, o => o.Id == adminId);
        Assert.Equal(["SMETA", "HIGG", "SLCP"], options.Schemes.Take(3).Select(s => s.Code)); // Another test adds schemes after these.
    }

    [Fact]
    public async Task A_gstin_is_checked_and_belongs_to_one_company()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);

        var badGstin = await sales.PostAsJsonAsync($"{Api}/companies", NewCompany() with { TaxId = "12345" });
        Assert.Equal("request.invalid", await ReadValidationAsync(badGstin, "TaxId"));

        var gstin = Gstin();
        var company = await (await sales.PostAsJsonAsync($"{Api}/companies", NewCompany() with { TaxId = gstin.ToLowerInvariant() }))
            .ReadAsync<CompanyResponse>();
        Assert.Equal(gstin, company.TaxId);
        Assert.Equal("Pending", company.Risk);
        Assert.Equal(Today, company.ClientSince);

        var duplicate = await sales.PostAsJsonAsync($"{Api}/companies", NewCompany() with { TaxId = gstin });
        var problem = await duplicate.ReadAsync<JsonElement>(HttpStatusCode.BadRequest);
        Assert.Equal("companies.tax_id_taken", problem.GetProperty("code").GetString());
        Assert.Contains("belongs to Northloom", problem.GetProperty("errors").GetProperty("TaxId")[0].GetString());

        var abroad = await (await sales.PostAsJsonAsync(
                $"{Api}/companies",
                NewCompany() with { Country = "Sweden", State = "Tamil Nadu", TaxId = $"SE{Random.Shared.Next(100000, 999999)}", DataRegion = "EuropeanUnion", EuTransferAllowed = true }))
            .ReadAsync<CompanyResponse>();
        Assert.Null(abroad.State);
        Assert.True(abroad.EuTransferAllowed);
    }

    [Fact]
    public async Task A_portal_id_belongs_to_one_facility_and_a_company_with_facilities_cannot_be_deleted()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var company = await (await sales.PostAsJsonAsync($"{Api}/companies", NewCompany())).ReadAsync<CompanyResponse>();
        var brand = await (await sales.PostAsJsonAsync($"{Api}/companies", NewCompany() with { Relationship = "Brand" }))
            .ReadAsync<CompanyResponse>();
        var sedexId = $"ZS{Random.Shared.Next(100000, 999999)}";

        var forBrand = await sales.PostAsJsonAsync($"{Api}/facilities", NewFacility(brand.Id, null));
        Assert.Equal("facilities.company_invalid", await forBrand.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var facility = await (await sales.PostAsJsonAsync($"{Api}/facilities", NewFacility(company.Id, sedexId)))
            .ReadAsync<FacilityResponse>();
        Assert.Equal(2, facility.ManDays);
        Assert.Equal(["Knitting", "Dyeing"], facility.Processes);
        Assert.Equal(sedexId, Assert.Single(facility.PortalIds).Value);
        Assert.Equal("Pongal", Assert.Single(facility.Blackouts).Reason);

        var repeated = await sales.PostAsJsonAsync($"{Api}/facilities", NewFacility(company.Id, sedexId));
        var problem = await repeated.ReadAsync<JsonElement>(HttpStatusCode.BadRequest);
        Assert.Contains("belongs to Unit 1 of Northloom", problem.GetProperty("errors").GetProperty("portalIds.SMETA")[0].GetString());

        // Saving the facility again with its own ID, a second ID and no blackout dates.
        var edited = await (await sales.PutAsJsonAsync(
                $"{Api}/facilities/{facility.Id}",
                NewFacility(company.Id, sedexId) with
                {
                    Workers = 1200,
                    PortalIds = [new("SMETA", sedexId), new("HIGG", $"W{sedexId}")],
                    Blackouts = [],
                }))
            .ReadAsync<FacilityResponse>();
        Assert.Equal(4, edited.ManDays);
        Assert.Equal(2, edited.PortalIds.Count);
        Assert.Empty(edited.Blackouts);

        var list = await (await sales.GetAsync($"{Api}/companies")).ReadAsync<List<CompanyListItem>>();
        Assert.Equal(1, list.Single(c => c.Id == company.Id).FacilityCount);

        // Companies and facilities are kept: nothing deletes them.
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await sales.DeleteAsync($"{Api}/facilities/{facility.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await sales.DeleteAsync($"{Api}/companies/{company.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_kyc_document_is_stored_encrypted_opened_with_a_reason_and_verified_by_operations()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var (otherSales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var company = await (await sales.PostAsJsonAsync($"{Api}/companies", NewCompany() with { OwnerId = salesId }))
            .ReadAsync<CompanyResponse>();
        var kyc = $"{Api}/companies/{company.Id}/kyc";

        var badPan = await sales.PostAsync(kyc, Upload("PAN", "12345", "pan.pdf"));
        Assert.Equal("kyc.pan_invalid", await badPan.ReadProblemCodeAsync(HttpStatusCode.BadRequest));
        var badFile = await sales.PostAsync(kyc, Upload("PAN", "AABCN4821K", "pan.exe"));
        Assert.Equal("kyc.file_type", await badFile.ReadProblemCodeAsync(HttpStatusCode.BadRequest));
        var noExpiry = await sales.PostAsync(kyc, Upload("Environmental permit", "TNPCB/44", "permit.pdf"));
        Assert.Equal("kyc.expiry_required", await noExpiry.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var document = await (await sales.PostAsync(kyc, Upload("PAN", "AABCN4821K", "pan.pdf"))).ReadAsync<KycDocumentResponse>();
        Assert.Equal("XXXXXX821K", document.Number);
        Assert.Equal("Pending", document.Status);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<Crm.Clients.Infrastructure.Persistence.ClientsDbContext>()
                .Companies.Where(c => c.Id == company.Id).SelectMany(c => c.KycDocuments).SingleAsync();
            Assert.DoesNotContain("AABCN4821K", stored.ProtectedNumber);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"{kyc}/{document.Id}/verify", null)).StatusCode);
        var notOwner = await otherSales.PostAsJsonAsync($"{kyc}/{document.Id}/open", new ReasonRequest("Curious"));
        Assert.Equal(HttpStatusCode.Forbidden, notOwner.StatusCode);

        var opened = await operations.PostAsJsonAsync($"{kyc}/{document.Id}/open", new ReasonRequest("Verifying the PAN"));
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal("application/pdf", opened.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF-test", await opened.Content.ReadAsStringAsync());

        var number = await (await operations.PostAsJsonAsync($"{kyc}/{document.Id}/reveal", new ReasonRequest("Verifying the PAN")))
            .ReadAsync<RevealResponse>();
        Assert.Equal("AABCN4821K", number.Value);

        var verified = await (await operations.PostAsync($"{kyc}/{document.Id}/verify", null)).ReadAsync<KycDocumentResponse>();
        Assert.Equal("Verified", verified.Status);
        Assert.StartsWith("Test Operations", verified.VerifiedByName);

        // Editing keeps the number when the mask comes back, and asks for verification again.
        var edited = await (await sales.PutAsync(
                $"{kyc}/{document.Id}", Upload("PAN", document.Number, null, expiresOn: Today.AddDays(10))))
            .ReadAsync<KycDocumentResponse>();
        Assert.Equal("Pending", edited.Status);
        Assert.True((await (await sales.GetAsync($"{Api}/companies")).ReadAsync<List<CompanyListItem>>())
            .Single(c => c.Id == company.Id).KycExpiring);

        // A document is replaced, never deleted.
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await sales.DeleteAsync($"{kyc}/{document.Id}")).StatusCode);
        Assert.Single((await (await sales.GetAsync($"{Api}/companies/{company.Id}")).ReadAsync<CompanyResponse>()).KycDocuments);
    }

    [Fact]
    public async Task A_contact_needs_consent_and_is_returned_masked()
    {
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        var company = await (await sales.PostAsJsonAsync($"{Api}/companies", NewCompany() with { OwnerId = salesId }))
            .ReadAsync<CompanyResponse>();
        var contacts = $"{Api}/companies/{company.Id}/contacts";
        var request = new ContactRequest("Priya Raman", "Facility head", "+91 98765 43210", "priya@northloom.example", true);

        var noConsent = await sales.PostAsJsonAsync(contacts, request with { Consent = false });
        Assert.Equal("companies.consent_required", await noConsent.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var contact = await (await sales.PostAsJsonAsync(contacts, request)).ReadAsync<ContactResponse>();
        Assert.Equal("+91 98XXXXXX10", contact.Phone);

        var renamed = await (await sales.PutAsJsonAsync(
                $"{contacts}/{contact.Id}", request with { FullName = "Priya R", Phone = contact.Phone, Email = contact.Email, Consent = false }))
            .ReadAsync<ContactResponse>();
        Assert.Equal("Priya R", renamed.FullName);

        var email = await (await sales.PostAsJsonAsync($"{contacts}/{contact.Id}/reveal", new RevealRequest("email", "Sending the quote")))
            .ReadAsync<RevealResponse>();
        Assert.Equal("priya@northloom.example", email.Value);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await sales.DeleteAsync($"{contacts}/{contact.Id}")).StatusCode);
    }

    internal static LeadRequest NewLead(Guid? ownerId) => new(
        "Northloom Knits", "SMETA", "Referral", "India", "Tiruppur", 320, 185000m, "Priya Raman", "Facility head",
        "+91 98765 43210", "priya@northloom.example", true, ownerId, "New", null, Today.AddDays(2), null);

    internal static CompanyRequest NewCompany() => new(
        "Northloom Knits Private Limited", "Northloom", "Factory", "India", "Tamil Nadu", "Tiruppur", Gstin(),
        "www.northloom.example", Guid.NewGuid(), "Active", "India", false);

    private static FacilityRequest NewFacility(Guid companyId, string? sedexId) => new(
        companyId, "Unit 1", "Knitwear", "T-shirts", 320, ["Knitting", "Dyeing", "Knitting"], true, "12 Mill Road", "Tiruppur",
        "641604", 11.1085, 77.3411, sedexId is null ? [] : [new PortalIdValue("smeta", sedexId)],
        [new BlackoutValue(Today.AddDays(10), Today.AddDays(13), "Pongal")]);

    private static string Gstin() =>
        $"33AAB{(char)('A' + Random.Shared.Next(26))}{(char)('A' + Random.Shared.Next(26))}{Random.Shared.Next(1000, 9999)}K1Z{Random.Shared.Next(0, 9)}";

    private static MultipartFormDataContent Upload(string type, string number, string? fileName, DateOnly? expiresOn = null)
    {
        var form = new MultipartFormDataContent { { new StringContent(type), "type" }, { new StringContent(number), "number" } };
        if (expiresOn is { } expires)
        {
            form.Add(new StringContent(expires.ToString("yyyy-MM-dd")), "expiresOn");
        }

        if (fileName is not null)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
        }

        return form;
    }

    private static async Task<string> ReadValidationAsync(HttpResponseMessage response, string field)
    {
        var problem = await response.ReadAsync<JsonElement>(HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"No error for {field}: {problem}");
        return "request.invalid";
    }
}
