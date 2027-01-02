using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Leads;
using Crm.SharedKernel.Security;

namespace Crm.Clients.UnitTests;

public class ClientRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 15);

    [Theory]
    [InlineData("+91 98765 43210", "+91 98XXXXXX10")]
    [InlineData("9876543210", "+91 98XXXXXX10")]
    [InlineData("+46 70 123 45 67", "+4 67XXXXXX67")]
    [InlineData("", "")]
    public void A_phone_number_shows_its_first_two_and_last_two_digits(string phone, string masked) =>
        Assert.Equal(masked, PersonalData.MaskPhone(phone));

    [Theory]
    [InlineData("priya@northloom.example", "prXXXX@northloom.example")]
    [InlineData("a@b.in", "aXXXX@b.in")]
    [InlineData(null, "")]
    public void An_email_shows_its_first_two_characters_and_its_domain(string? email, string masked) =>
        Assert.Equal(masked, PersonalData.MaskEmail(email));

    [Fact]
    public void Other_values_show_only_their_last_four_characters()
    {
        Assert.Equal("XXXXXX821K", PersonalData.MaskTail("AABCN4821K"));
        Assert.Equal("XXX", PersonalData.MaskTail("abc"));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(200, 1)]
    [InlineData(201, 2)]
    [InlineData(500, 2)]
    [InlineData(1000, 3)]
    [InlineData(1001, 4)]
    public void Man_days_follow_the_number_of_workers(int workers, int manDays) =>
        Assert.Equal(manDays, Facility.ManDaysFor(workers));

    [Fact]
    public void A_lost_lead_keeps_its_reason_and_has_no_follow_up_until_it_is_reopened()
    {
        var lead = Lead.Create(Details(), LeadStage.New, null, Today.AddDays(2), Guid.NewGuid(), Now);

        lead.MoveTo(LeadStage.Lost, "Price", Now);
        Assert.Equal("Price", lead.LostReason);
        Assert.Null(lead.NextFollowUpOn);

        lead.MoveTo(LeadStage.Contacted, null, Now);
        Assert.Null(lead.LostReason);
    }

    [Fact]
    public void A_company_outside_india_has_no_state_and_eu_transfer_applies_only_to_the_eu_region()
    {
        var company = Company.Create(
            new CompanyDetails("Nordvik AB", " ", CompanyRelationship.Brand, "Sweden", "Tamil Nadu", "Gothenburg", "se5566", null,
                null, CompanyStatus.Active, DataRegion.India, EuTransferAllowed: true),
            Today, Now);

        Assert.Null(company.State);
        Assert.Equal("Nordvik AB", company.TradeName);
        Assert.Equal("SE5566", company.TaxId);
        Assert.False(company.EuTransferAllowed);
        Assert.Equal(RiskLevel.Pending, company.Risk);
    }

    [Theory]
    [InlineData(null, false, KycStatus.Pending)]
    [InlineData(null, true, KycStatus.Verified)]
    [InlineData(90, true, KycStatus.Verified)]
    [InlineData(30, true, KycStatus.Expiring)]
    [InlineData(30, false, KycStatus.Pending)]
    [InlineData(-1, true, KycStatus.Overdue)]
    [InlineData(-1, false, KycStatus.Overdue)]
    public void A_kyc_document_is_overdue_once_expired_and_expiring_thirty_days_before(int? expiresInDays, bool verified, KycStatus expected)
    {
        var company = Company.Create(
            new CompanyDetails("Northloom", "Northloom", CompanyRelationship.Factory, "India", null, null, null, null, null,
                CompanyStatus.Active, DataRegion.India, false),
            Today, Now);
        var document = company.AddKycDocument(
            new KycDocumentDetails("PAN", "protected", "821K", 10, null, expiresInDays is { } days ? Today.AddDays(days) : null),
            new KycFile(Guid.NewGuid(), "pan.pdf"), Guid.NewGuid(), Now);
        if (verified)
        {
            document.Verify(Guid.NewGuid(), Now);
        }

        Assert.Equal(expected, document.StatusOn(Today));
    }

    [Fact]
    public void Replacing_a_verified_document_asks_for_verification_again()
    {
        var company = Company.Create(
            new CompanyDetails("Northloom", "Northloom", CompanyRelationship.Factory, "India", null, null, null, null, null,
                CompanyStatus.Active, DataRegion.India, false),
            Today, Now);
        var details = new KycDocumentDetails("PAN", "protected", "821K", 10, null, null);
        var document = company.AddKycDocument(details, new KycFile(Guid.NewGuid(), "pan.pdf"), Guid.NewGuid(), Now);
        document.Verify(Guid.NewGuid(), Now);

        document.Replace(details, null);

        Assert.Equal(KycStatus.Pending, document.StatusOn(Today));
    }

    [Fact]
    public void Portal_ids_are_replaced_by_scheme_and_an_empty_value_removes_one()
    {
        var facility = Facility.Create(
            Guid.NewGuid(), new FacilityDetails("Unit 1", null, null, 300, ["Knitting", " Knitting ", ""], false, null, null, null, null, null), Now);
        facility.SetPortalIds([new("smeta", "ZS1"), new("HIGG", "W1")]);
        var kept = facility.PortalIds.Single(p => p.SchemeCode == "SMETA");

        facility.SetPortalIds([new("SMETA", "ZS1"), new("HIGG", " ")]);

        Assert.Same(kept, Assert.Single(facility.PortalIds));
        Assert.Equal(["Knitting"], facility.Processes);
    }

    private static LeadDetails Details() => new(
        "Northloom Knits", "SMETA", "Referral", "India", "Tiruppur", 320, 185000m, "Priya", null, "+91 98765 43210", null, null, null);
}
