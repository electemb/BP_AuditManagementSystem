using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Enrollments;

namespace Crm.Clients.UnitTests;

public class CommercialRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 15);
    private static readonly Guid Sales = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();
    private const decimal Limit = 10m;

    [Theory]
    [InlineData(2027, 1, 15, "2026-27")]
    [InlineData(2027, 3, 31, "2026-27")]
    [InlineData(2027, 4, 1, "2027-28")]
    [InlineData(2099, 12, 1, "2099-00")]
    public void The_financial_year_runs_from_april_to_march(int year, int month, int day, string expected) =>
        Assert.Equal(expected, FinancialYear.Of(new DateOnly(year, month, day)));

    [Fact]
    public void Document_numbers_carry_the_financial_year()
    {
        Assert.Equal("QT-2026-27-007", Quotation.NumberFor("2026-27", 7));
        Assert.Equal("AGR-2026-27-012", Agreement.NumberFor("2026-27", 12));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(200, 1)]
    [InlineData(201, 2)]
    [InlineData(1000, 3)]
    [InlineData(1001, 4)]
    [InlineData(250000, 4)]
    public void Man_days_come_from_the_first_size_band_the_factory_fits(int workers, int days) =>
        Assert.Equal(days, Card().ManDaysFor(workers));

    [Fact]
    public void A_rate_card_fills_four_fees_and_is_priced_in_the_region_currency()
    {
        var india = Card();
        Assert.Equal("INR", india.Currency);
        Assert.Equal(
            [new FeeLine("Audit man-days", 3, 21000), new FeeLine("Travel", 1, 6500), new FeeLine("Lodging", 2, 3200), new FeeLine("Report fee", 1, 9000)],
            india.FeesFor(800));
        // One man-day still needs one night.
        Assert.Equal(new FeeLine("Lodging", 1, 3200), india.FeesFor(50)[2]);

        var abroad = Card(RateRegion.International);
        Assert.Equal("USD", abroad.Currency);
        Assert.Equal(new FeeLine("Travel", 1, 380), abroad.FeesFor(50)[1]);
        Assert.Equal(RateRegion.International, RateCard.RegionOf("Bangladesh"));
        Assert.Equal(RateRegion.India, RateCard.RegionOf("india"));
        Assert.True(india.IsValidOn(Today));
        Assert.False(india.IsValidOn(Today.AddYears(2)));
    }

    [Fact]
    public void Tax_depends_on_where_the_client_is()
    {
        Assert.Equal(TaxTreatment.Export, Quotation.TreatmentFor("USD", null, "Tamil Nadu"));
        Assert.Equal(TaxTreatment.IntraState, Quotation.TreatmentFor("INR", " tamil nadu ", "Tamil Nadu"));
        Assert.Equal(TaxTreatment.InterState, Quotation.TreatmentFor("INR", "Karnataka", "Tamil Nadu"));
        Assert.Equal(TaxTreatment.InterState, Quotation.TreatmentFor("INR", null, "Tamil Nadu"));
    }

    [Fact]
    public void Totals_take_the_discount_off_before_tax_and_round_to_whole_units()
    {
        var quotation = Draft(discount: 5, reason: "Second facility");

        Assert.Equal(60700m, quotation.Subtotal);
        Assert.Equal(57665m, quotation.Net);
        Assert.Equal(10380m, quotation.Tax);
        Assert.Equal(68045m, quotation.Total);
        Assert.Equal(2m, quotation.ManDays);
        Assert.Equal(DiscountApproval.NotNeeded, quotation.DiscountApproval);

        var export = Draft(treatment: TaxTreatment.Export);
        Assert.Equal(0m, export.Tax);
        Assert.Equal(0m, export.TaxRatePercent);
        Assert.Equal(export.Net, export.Total);
    }

    [Fact]
    public void A_draft_is_edited_in_place_and_keeps_one_revision()
    {
        var quotation = Draft();
        Assert.Equal(QuotationStatus.Draft, quotation.Status);
        Assert.Equal(1, quotation.Revision);

        Assert.True(quotation.Edit(Terms(discount: 10, reason: "Loyal client", note: "As discussed"), Limit, Now));

        var only = Assert.Single(quotation.Revisions);
        Assert.Equal("As discussed", only.Note);
        Assert.Equal(54630m, only.NetAmount);
        Assert.Equal("Loyal client", quotation.DiscountReason);
        Assert.Equal(DiscountApproval.NotNeeded, quotation.DiscountApproval);
        Assert.False(quotation.Revise(Terms(), Limit, Sales, Now));
    }

    [Fact]
    public void A_discount_above_the_limit_must_be_approved_before_sending()
    {
        var quotation = Draft(discount: 15, reason: "Strategic account");
        Assert.Equal(DiscountApproval.Needed, quotation.DiscountApproval);
        Assert.False(quotation.Send("Email", "Priya Raman", null, Now));

        Assert.True(quotation.ApproveDiscount(Admin, Now));
        Assert.False(quotation.ApproveDiscount(Admin, Now));
        Assert.Equal(Admin, quotation.DiscountApprovedBy);
        Assert.True(quotation.Send("Email", "Priya Raman", " Please review ", Now));
        Assert.Equal(QuotationStatus.Sent, quotation.Status);
        Assert.Equal("Please review", quotation.SentMessage);

        // Changing the fees asks for approval again.
        Assert.True(quotation.Revise(Terms(discount: 15, reason: "Strategic account", note: "Travel removed"), Limit, Sales, Now));
        Assert.Equal(DiscountApproval.Needed, quotation.DiscountApproval);
        Assert.Null(quotation.DiscountApprovedBy);
        Assert.False(quotation.Accept(Today, Now));
    }

    [Fact]
    public void A_revision_keeps_the_history_and_moves_to_negotiation()
    {
        var quotation = Sent();
        Assert.False(quotation.Edit(Terms(), Limit, Now));

        Assert.True(quotation.Revise(Terms(discount: 5, reason: "Volume", note: "5% for two audits"), Limit, Sales, Now.AddDays(1)));

        Assert.Equal(2, quotation.Revision);
        Assert.Equal(QuotationStatus.Negotiation, quotation.Status);
        Assert.Equal([60700m, 57665m], quotation.Revisions.OrderBy(r => r.Revision).Select(r => r.NetAmount));
        Assert.Equal("5% for two audits", quotation.Revisions.Single(r => r.Revision == 2).Note);
    }

    [Fact]
    public void An_open_quotation_expires_is_rejected_or_is_accepted_once()
    {
        var quotation = Sent();
        Assert.False(quotation.IsExpired(Today.AddDays(30)));
        Assert.True(quotation.IsExpired(Today.AddDays(31)));
        Assert.False(Draft().IsExpired(Today.AddDays(31)));

        Assert.True(quotation.Reject(" Chose another firm ", Now));
        Assert.Equal("Chose another firm", quotation.RejectedReason);
        Assert.False(quotation.IsLive);
        Assert.False(quotation.Accept(Today, Now));
        Assert.False(quotation.Reject("Again", Now));

        var accepted = Sent();
        Assert.True(accepted.Accept(Today, Now));
        Assert.Equal(QuotationStatus.Accepted, accepted.Status);
        Assert.Equal(Today, accepted.AcceptedOn);
        Assert.False(accepted.Revise(Terms(note: "Late change"), Limit, Sales, Now));
        Assert.False(accepted.Reject("Too late", Now));
    }

    [Fact]
    public void An_agreement_is_signed_once_through_its_link()
    {
        var agreement = Agreement.Create("AGR-2026-27-001", Sent(), SigningMethod.ESignature, " Priya Raman ", Today, 50, "{}", Sales, Now);
        Assert.Equal(AgreementStatus.AwaitingClient, agreement.Status);
        Assert.Equal("Priya Raman", agreement.SignatoryName);

        Assert.True(agreement.IssueLink("hash-1", Now));
        Assert.Equal(AgreementLinkState.Open, agreement.LinkStateAt(Now.AddDays(29)));
        Assert.Equal(AgreementLinkState.Expired, agreement.LinkStateAt(Now.AddDays(30)));
        Assert.True(agreement.IssueLink("hash-2", Now.AddDays(30)));
        Assert.Equal("hash-2", agreement.LinkTokenHash);

        Assert.True(agreement.SignByClient(" P. Raman ", new ConsentOrigin("203.0.113.9", new string('a', 500)), Today, Now.AddDays(31)));
        Assert.Equal(AgreementStatus.Signed, agreement.Status);
        Assert.Equal("P. Raman", agreement.SignedByName);
        Assert.Equal(Today, agreement.SignedOn);
        Assert.Equal(400, agreement.SignedUserAgent!.Length);
        // The client can still open the signed agreement through the link.
        Assert.Equal(AgreementLinkState.Open, agreement.LinkStateAt(Now.AddDays(32)));

        Assert.False(agreement.SignByClient("Someone Else", new ConsentOrigin(null, null), Today, Now));
        Assert.False(agreement.RecordSignedCopy(new SignedCopy(Guid.NewGuid(), "signed.pdf"), Today, Sales, Now));
        Assert.False(agreement.Withdraw(Now));
        Assert.False(agreement.IssueLink("hash-3", Now));
    }

    [Fact]
    public void An_unsigned_agreement_can_be_withdrawn_or_signed_on_paper()
    {
        var withdrawn = Agreement.Create("AGR-2026-27-002", Sent(), SigningMethod.ESignature, "Priya Raman", Today, 100, "{}", Sales, Now);
        withdrawn.IssueLink("hash", Now);
        Assert.True(withdrawn.Withdraw(Now));
        Assert.Equal(AgreementLinkState.Closed, withdrawn.LinkStateAt(Now));
        Assert.False(withdrawn.SignByClient("Priya Raman", new ConsentOrigin(null, null), Today, Now));

        var paper = Agreement.Create("AGR-2026-27-003", Sent(), SigningMethod.SignedCopy, "Priya Raman", Today, 100, "{}", Sales, Now);
        var copy = new SignedCopy(Guid.NewGuid(), "signed.pdf");
        Assert.True(paper.RecordSignedCopy(copy, Today.AddDays(-2), Sales, Now));
        Assert.Equal(AgreementStatus.Signed, paper.Status);
        Assert.Equal("Priya Raman", paper.SignedByName);
        Assert.Equal(Today.AddDays(-2), paper.SignedOn);
        Assert.Equal(copy.FileId, paper.SignedFileId);
        Assert.Equal(Sales, paper.RecordedBy);
    }

    private static RateCard Card(RateRegion region = RateRegion.India) => RateCard.Create(
        new RateCardDetails(
            "SMETA", region, 21000, 9000, 3200, 0, Today.AddMonths(-6), Today.AddMonths(6),
            [new SizeBand(99999, 4), new SizeBand(200, 1), new SizeBand(1000, 3), new SizeBand(500, 2)]),
        Now);

    private static QuotationTerms Terms(decimal discount = 0, string? reason = null, string? note = null) => new(
        Today, Today.AddDays(30), Card().FeesFor(320), discount, reason, note);

    private static Quotation Draft(decimal discount = 0, string? reason = null, TaxTreatment treatment = TaxTreatment.IntraState) =>
        Quotation.Create(
            "QT-2026-27-001",
            new QuotationSubject(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "SMETA", treatment == TaxTreatment.Export ? "USD" : "INR", treatment, 18, Sales),
            Terms(discount, reason), Limit, Sales, Now);

    private static Quotation Sent()
    {
        var quotation = Draft();
        Assert.True(quotation.Send("WhatsApp", "Priya Raman", null, Now));
        return quotation;
    }
}
