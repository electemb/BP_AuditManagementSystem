using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using static Crm.IntegrationTests.ApiClient;
using ReasonRequest = Crm.Auditors.Contracts.ReasonRequest;
using RevealRequest = Crm.Auditors.Contracts.RevealRequest;
using RevealResponse = Crm.Auditors.Contracts.RevealResponse;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuditorsTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = QuotationsTests.Today;
    private const string Auditors = $"{Api}/auditors";
    private const string Firms = $"{Api}/audit-firms";

    [Fact]
    public async Task Operations_keeps_the_audit_firms()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var name = $"Southline Assurance {Guid.NewGuid():N}";

        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync(Firms, Firm(name))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync(Firms, Firm(name))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Firms, Firm(" ", phone: "12", email: "nope", to: Today.AddDays(-1))), "Name", "Phone", "Email", "ContractTo");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Firms, Firm(name, fileName: "contract.exe")), "file");

        var firm = await (await operations.PostAsync(Firms, Firm(name, fileName: "contract.pdf"))).ReadAsync<AuditFirmResponse>();
        Assert.Equal("Active", firm.Status);
        Assert.Equal("contract.pdf", firm.ContractFileName);
        Assert.Empty(firm.Auditors);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Firms, Firm(name.ToUpperInvariant())), "name");

        // An administrator may change a firm but not add one.
        var ended = await (await admin.PutAsync($"{Firms}/{firm.Id}", Firm(name, status: "Ended"))).ReadAsync<AuditFirmResponse>();
        Assert.Equal("Ended", ended.Status);
        Assert.Equal("contract.pdf", ended.ContractFileName);

        var contract = await operations.GetAsync($"{Firms}/{firm.Id}/contract");
        Assert.Equal("application/pdf", contract.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.SignedInAsync(RoleNames.Reviewer)).Client.GetAsync($"{Firms}/{firm.Id}/contract")).StatusCode);

        var list = await (await finance.GetAsync(Firms)).ReadAsync<AuditFirmListResponse>();
        Assert.Contains(list.Items, f => f.Id == firm.Id);
        Assert.False(list.CanCreate);

        // An ended firm takes no new auditors.
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(External() with { FirmId = firm.Id })), "FirmId");
    }

    [Fact]
    public async Task An_external_auditor_is_onboarded_step_by_step()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (reviewer, _) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var company = await (await sales.PostAsJsonAsync($"{Api}/companies", ClientsTests.NewCompany())).ReadAsync<CompanyResponse>();
        var firm = await (await operations.PostAsync(Firms, Firm($"Bengal Compliance {Guid.NewGuid():N}"))).ReadAsync<AuditFirmResponse>();

        var options = await (await operations.GetAsync($"{Auditors}/options")).ReadAsync<AuditorOptionsResponse>();
        Assert.Contains("Erode", options.Cities);
        Assert.Contains(options.Schemes, s => s.Code == "SMETA");
        Assert.Contains(options.Firms, f => f.Id == firm.Id);
        Assert.Contains(options.Companies, c => c.Id == company.Id);

        var good = External() with
        {
            FirmId = firm.Id,
            Conflicts = [new ConflictLine(company.Id, "Worked here until 2024")],
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync(Auditors, Form(good))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Auditors)).StatusCode);

        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { FullName = "", Languages = [], Rate = null })), "FullName", "Languages", "Rate");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good with { Pan = null })), "Pan");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good with { AccountNumber = " " })), "AccountNumber");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good with { BankName = null })), "BankName");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Qualifications = [Line("NOPE")] })), "Qualifications[0].SchemeCode");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Qualifications = [Line("SMETA") with { FileKey = "proof-0" }] })), "Qualifications[0].File");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Conflicts = [new ConflictLine(Guid.NewGuid(), "Unknown")] })), "Conflicts[0].CompanyId");

        var withProof = good with { Qualifications = [Line("SMETA") with { FileKey = "proof-0" }, Line("HIGG", daysLeft: 20)] };
        var created = await (await operations.PostAsync(Auditors, Form(withProof, ("proof-0", "certificate.pdf"), ("idFile", "passport.jpg"))))
            .ReadAsync<AuditorResponse>();
        Assert.Equal("Onboarding", created.Status);
        Assert.Equal(firm.Name, created.FirmName);
        Assert.Equal(new OnboardingResponse(false, false, false, true), created.Onboarding);
        Assert.Contains("XXXX", created.Phone);
        Assert.Contains("XXXX", created.Email);
        Assert.Equal(["Valid", "Expiring"], created.Qualifications.OrderByDescending(q => q.ValidTo).Select(q => q.Status));
        Assert.Equal("certificate.pdf", created.Qualifications.Single(q => q.SchemeCode == "SMETA").ProofFileName);
        Assert.Equal(company.TradeName, Assert.Single(created.Conflicts).CompanyName);
        Assert.Equal("XXXXXX821K", created.Terms!.Pan);
        Assert.Equal("passport.jpg", created.Terms.IdFileName);
        Assert.Equal("XXXXXXX3318", created.Bank!.AccountNumber);
        Assert.Equal(new AuditorRights(true, true, true, false, true), created.Can);
        var url = $"{Auditors}/{created.Id}";

        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good)), "Email");

        // Who sees what.
        var forAdmin = await (await admin.GetAsync(url)).ReadAsync<AuditorResponse>();
        Assert.NotNull(forAdmin.Terms);
        Assert.Null(forAdmin.Terms.Pan);
        Assert.True(forAdmin.Terms.PanOnFile);
        Assert.Null(forAdmin.Bank);
        Assert.False(forAdmin.MaySeeBank);
        var forFinance = await (await finance.GetAsync(url)).ReadAsync<AuditorResponse>();
        Assert.Equal(new AuditorRights(false, false, true, true, false), forFinance.Can);
        var forReviewer = await (await reviewer.GetAsync(url)).ReadAsync<AuditorResponse>();
        Assert.Null(forReviewer.Terms);
        Assert.Null(forReviewer.Bank);

        Assert.Equal(good.Phone, (await (await admin.PostAsJsonAsync($"{url}/reveal", new RevealRequest("phone", "Calling about an offer"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal(good.Email, (await (await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("email", "Sending the terms"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal("AABCN4821K", (await (await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("pan", "Checking the KYC"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal("50100223318", (await (await finance.PostAsJsonAsync($"{url}/reveal", new RevealRequest("account", "Paying the fee"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("account", "Curious"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsJsonAsync($"{url}/reveal", new RevealRequest("phone", "Curious"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.PostAsJsonAsync($"{url}/reveal", new RevealRequest("pan", "Curious"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("salary", "x")), "Field", "Reason");

        var proofId = created.Qualifications.Single(q => q.SchemeCode == "SMETA").Id;
        Assert.Equal("application/pdf", (await reviewer.GetAsync($"{url}/qualifications/{proofId}/file")).Content.Headers.ContentType?.MediaType);
        Assert.Equal("image/jpeg", (await operations.PostAsJsonAsync($"{url}/id-document/open", new ReasonRequest("Verifying identity"))).Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsJsonAsync($"{url}/id-document/open", new ReasonRequest("Curious"))).StatusCode);

        // Onboarding: three steps, then active.
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{url}/onboarding/Kyc", null)).StatusCode);
        Assert.Equal("Onboarding", (await (await operations.PostAsync($"{url}/onboarding/Kyc", null)).ReadAsync<AuditorResponse>()).Status);
        Assert.Equal("auditors.step_not_open", await (await operations.PostAsync($"{url}/onboarding/Kyc", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("auditors.step_not_open", await (await operations.PostAsync($"{url}/onboarding/Bank", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        (await operations.PostAsync($"{url}/onboarding/Terms", null)).EnsureSuccessStatusCode();
        var active = await (await admin.PostAsync($"{url}/onboarding/Nda", null)).ReadAsync<AuditorResponse>();
        Assert.Equal("Active", active.Status);

        // An edit that sends the masked values and no numbers keeps what is stored.
        var edit = good with
        {
            Phone = created.Phone, Email = created.Email, Pan = null, AccountNumber = null, BankName = null, Ifsc = null, BaseCity = "Chennai",
            KycVerified = true, TermsSigned = true, NdaSigned = true,
            Qualifications = [new QualificationLine(proofId, "SMETA", "RSCA-99", Today.AddDays(-10), Today.AddDays(400), null)],
            Conflicts = [],
        };
        var edited = await (await admin.PutAsync(url, Form(edit))).ReadAsync<AuditorResponse>();
        Assert.Equal("Chennai", edited.BaseCity);
        Assert.Equal("Active", edited.Status);
        Assert.Empty(edited.Conflicts);
        var kept = Assert.Single(edited.Qualifications);
        Assert.Equal(("RSCA-99", "certificate.pdf"), (kept.RegistrationNumber, kept.ProofFileName));
        Assert.Equal(good.Phone, (await (await admin.PostAsJsonAsync($"{url}/reveal", new RevealRequest("phone", "Checking the edit"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal("50100223318", (await (await finance.PostAsJsonAsync($"{url}/reveal", new RevealRequest("account", "Checking the edit"))).ReadAsync<RevealResponse>()).Value);
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsync(url, Form(edit with { Phone = "+91 98XXXXXX99" })), "Phone");

        var listed = (await (await reviewer.GetAsync(Auditors)).ReadAsync<AuditorListResponse>()).Items.Single(a => a.Id == created.Id);
        Assert.Equal(("External", "Active", firm.Name), (listed.Type, listed.Status, listed.FirmName));
        var firms = await (await operations.GetAsync(Firms)).ReadAsync<AuditFirmListResponse>();
        Assert.Contains(firms.Items.Single(f => f.Id == firm.Id).Auditors, a => a.Id == created.Id);
    }

    [Fact]
    public async Task Qualifications_leave_and_the_end_of_an_engagement()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var created = await (await operations.PostAsync(Auditors, Form(Internal()))).ReadAsync<AuditorResponse>();
        Assert.Equal("Active", created.Status);
        Assert.Null(created.Onboarding);
        Assert.Null(created.Bank);
        var url = $"{Auditors}/{created.Id}";

        // Qualifications.
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{url}/qualifications", Qualification("HIGG", "FEM-1", "proof.pdf"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/qualifications", Qualification("HIGG", "FEM-1", null)), "file");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync($"{url}/qualifications", Qualification("", "", "proof.pdf", to: Today.AddDays(-400))), "SchemeCode", "RegistrationNumber", "ValidTo");
        var added = await (await operations.PostAsync($"{url}/qualifications", Qualification("HIGG", "fem-v-20711", "proof.pdf"))).ReadAsync<AuditorResponse>();
        var higg = added.Qualifications.Single(q => q.SchemeCode == "HIGG");
        Assert.Equal(("FEM-V-20711", "proof.pdf", "Valid"), (higg.RegistrationNumber, higg.ProofFileName, higg.Status));

        var changed = await (await operations.PutAsync($"{url}/qualifications/{higg.Id}", Qualification("HIGG", "FEM-V-20711", null, to: Today.AddDays(-1))))
            .ReadAsync<AuditorResponse>();
        Assert.Equal(("Expired", "proof.pdf"), (changed.Qualifications.Single(q => q.Id == higg.Id).Status, changed.Qualifications.Single(q => q.Id == higg.Id).ProofFileName));
        var removed = await (await operations.DeleteAsync($"{url}/qualifications/{higg.Id}")).ReadAsync<AuditorResponse>();
        Assert.DoesNotContain(removed.Qualifications, q => q.Id == higg.Id);
        Assert.Equal(
            "auditors.qualification_not_found",
            await (await operations.DeleteAsync($"{url}/qualifications/{higg.Id}")).ReadProblemCodeAsync(HttpStatusCode.NotFound));

        // Leave. An employee declares no availability.
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Leave", "Gardening", Today.AddDays(5), Today.AddDays(3))), "Label", "To");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Available", null, Today, Today.AddDays(30))), "kind");
        var onLeave = await (await operations.PostAsJsonAsync(
                $"{url}/availability", new AvailabilityRequest("Leave", "Annual leave", Today.AddDays(3), Today.AddDays(5))))
            .ReadAsync<AuditorResponse>();
        var leave = Assert.Single(onLeave.Availability);
        Assert.Equal(("Leave", "Annual leave"), (leave.Kind, leave.Label));
        Assert.Empty((await (await operations.DeleteAsync($"{url}/availability/{leave.Id}")).ReadAsync<AuditorResponse>()).Availability);

        // Ending needs a reason, and closes the record.
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/end", new ReasonRequest("no")), "Reason");
        var ended = await (await operations.PostAsJsonAsync($"{url}/end", new ReasonRequest("Left the company"))).ReadAsync<AuditorResponse>();
        Assert.Equal(("Ended", Today, "Left the company"), (ended.Status, ended.EndedOn!.Value, ended.EndReason));
        Assert.False(ended.Can.Update);
        Assert.Equal("auditors.ended", await (await operations.PutAsync(url, Form(Internal()))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("auditors.ended", await (await operations.PostAsJsonAsync($"{url}/end", new ReasonRequest("Again, please"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task An_auditor_signing_in_sees_no_one_in_the_pool_yet()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditor, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var created = await (await operations.PostAsync(Auditors, Form(Internal()))).ReadAsync<AuditorResponse>();

        // Auditors hold the pool permissions for their own record only, and no record is linked to an account yet.
        Assert.Empty((await (await auditor.GetAsync(Auditors)).ReadAsync<AuditorListResponse>()).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await auditor.GetAsync($"{Auditors}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PutAsync($"{Auditors}/{created.Id}", Form(Internal()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{Auditors}/{created.Id}/end", new ReasonRequest("Not mine to end"))).StatusCode);
        Assert.Empty((await (await auditor.GetAsync(Firms)).ReadAsync<AuditFirmListResponse>()).Items);
        Assert.Empty((await (await auditor.GetAsync($"{Auditors}/options")).ReadAsync<AuditorOptionsResponse>()).Companies);
    }

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@auditors.example";

    private static QualificationLine Line(string scheme, int daysLeft = 400) =>
        new(null, scheme, $"REG-{Random.Shared.Next(10000, 99999)}", Today.AddDays(daysLeft - 730), Today.AddDays(daysLeft), null);

    private static AuditorRequest External() => new(
        "Anitha Joseph", "External", null, "Erode", "+91 98840 31507", Unique("anitha"), ["English", "Tamil"], ["South India"],
        [Line("SMETA")], "PerDay", 9000, Today, Today.AddDays(365), "AABCN4821K", false, false, false, "Sample Bank", "SMPL0001184", "50100223318", []);

    private static AuditorRequest Internal() => new(
        "Vignesh Kumar", "Internal", null, "Coimbatore", "+91 98840 31536", Unique("vignesh"), ["English", "Tamil", "Hindi"], ["South India"],
        [Line("SMETA")], null, 6200, null, null, null, false, false, false, null, null, null, []);

    private static MultipartFormDataContent Form(AuditorRequest request, params (string Key, string FileName)[] files) =>
        EnrollmentsTests.Form(request, files);

    private static MultipartFormDataContent Fields(string? fileName, params (string Name, string? Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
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

    private static MultipartFormDataContent Firm(
        string name, string status = "Active", string phone = "+91 44 5550 0118", string email = "ops@southline.example", DateOnly? to = null,
        string? fileName = null) => Fields(
        fileName, ("name", name), ("city", "Chennai"), ("taxId", "33ACNFS2218R1ZF"), ("contactName", "Ramya Iyer"), ("phone", phone), ("email", email),
        ("status", status), ("contractFrom", Today.ToString("yyyy-MM-dd")), ("contractTo", (to ?? Today.AddDays(365)).ToString("yyyy-MM-dd")));

    private static MultipartFormDataContent Qualification(string scheme, string registration, string? fileName, DateOnly? to = null) => Fields(
        fileName, ("schemeCode", scheme), ("registrationNumber", registration), ("validFrom", Today.AddDays(-365).ToString("yyyy-MM-dd")),
        ("validTo", (to ?? Today.AddDays(365)).ToString("yyyy-MM-dd")));
}
