using Crm.Clients.Domain.Billing;

namespace Crm.Clients.UnitTests;

public class BillingRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 15);
    private static readonly Guid Finance = Guid.NewGuid();

    [Fact]
    public void Document_numbers_carry_the_financial_year()
    {
        Assert.Equal("PI-2026-27-004", Proforma.NumberFor("2026-27", 4));
        Assert.Equal("RC-2026-27-120", Payment.NumberFor("2026-27", 120));
    }

    [Theory]
    [InlineData(71626, 100, 71626)]
    [InlineData(71626, 50, 35813)]
    [InlineData(71625, 50, 35813)]
    [InlineData(71625, 30, 21488)]
    public void The_advance_is_a_share_of_the_total_in_whole_units(decimal total, int percent, decimal expected) =>
        Assert.Equal(expected, Proforma.AdvanceOf(total, percent));

    [Fact]
    public void A_new_proforma_is_due_in_a_week_and_unpaid()
    {
        var proforma = New(50);

        Assert.Equal(35813m, proforma.Amount);
        Assert.Equal(Today.AddDays(7), proforma.DueOn);
        Assert.Equal(ProformaStatus.Unpaid, proforma.StatusOn(Today));
        Assert.Equal(ProformaStatus.Unpaid, proforma.StatusOn(Today.AddDays(7)));
        Assert.Equal(ProformaStatus.Overdue, proforma.StatusOn(Today.AddDays(8)));
        Assert.Null(proforma.Clearance);
    }

    [Fact]
    public void Part_payments_add_up_and_clear_the_audit_once_the_advance_is_in()
    {
        var proforma = New(50);

        Assert.NotNull(proforma.Receive("RC-1", Paid(10000, "UTR1"), Finance, Now));
        Assert.Equal(ProformaStatus.PartPaid, proforma.StatusOn(Today.AddDays(30)));
        Assert.Equal(25813m, proforma.AdvanceDue);
        Assert.Null(proforma.Clearance);

        Assert.NotNull(proforma.Receive("RC-2", Paid(25813, "UTR2"), Finance, Now));
        Assert.Equal(ProformaStatus.Paid, proforma.StatusOn(Today));
        Assert.Equal(SchedulingClearance.AdvanceReceived, proforma.Clearance);
        Assert.Equal(0m, proforma.AdvanceDue);
        Assert.Equal(35813m, proforma.Outstanding);
    }

    [Fact]
    public void A_payment_cannot_be_more_than_the_fee_still_due()
    {
        var proforma = New(50);

        Assert.Null(proforma.Receive("RC-1", Paid(0, "UTR0"), Finance, Now));
        Assert.Null(proforma.Receive("RC-1", Paid(71627, "UTR1"), Finance, Now));
        Assert.NotNull(proforma.Receive("RC-1", Paid(71626, "UTR1"), Finance, Now));
        Assert.Null(proforma.Receive("RC-2", Paid(1, "UTR2"), Finance, Now));
        Assert.Equal(0m, proforma.Outstanding);
    }

    [Fact]
    public void The_advance_can_change_only_before_any_payment()
    {
        var proforma = New(100);

        Assert.False(proforma.ChangeAdvance(0, Today.AddDays(10), Now));
        Assert.False(proforma.ChangeAdvance(101, Today.AddDays(10), Now));
        Assert.True(proforma.ChangeAdvance(30, Today.AddDays(10), Now));
        Assert.Equal(21488m, proforma.Amount);
        Assert.Equal(Today.AddDays(10), proforma.DueOn);

        proforma.Receive("RC-1", Paid(100, "UTR1"), Finance, Now);
        Assert.False(proforma.ChangeAdvance(50, Today.AddDays(10), Now));
        Assert.Equal(30, proforma.AdvancePercent);
    }

    [Fact]
    public void A_credit_exception_clears_the_audit_once_and_only_while_the_advance_is_due()
    {
        var proforma = New(100);
        proforma.Receive("RC-1", Paid(1626, "UTR1"), Finance, Now);

        Assert.True(proforma.ApproveCredit("Buyer pays on 30-day terms", Today.AddDays(30), null, Finance, Today, Now));
        Assert.Equal(SchedulingClearance.CreditException, proforma.Clearance);
        Assert.Equal(70000m, proforma.Credit!.Amount);
        Assert.False(proforma.ApproveCredit("Again", Today.AddDays(30), null, Finance, Today, Now));

        var untouched = New(100);
        untouched.ApproveCredit("Buyer pays on 30-day terms", Today.AddDays(30), null, Finance, Today, Now);
        Assert.False(untouched.ChangeAdvance(50, Today.AddDays(10), Now));

        var paid = New(100);
        paid.Receive("RC-2", Paid(71626, "UTR2"), Finance, Now);
        Assert.False(paid.ApproveCredit("Not needed", Today.AddDays(30), null, Finance, Today, Now));
    }

    [Fact]
    public void A_tax_invoice_needs_the_advance_or_a_credit_exception_and_is_raised_once()
    {
        var proforma = New(50);
        Assert.Null(proforma.RaiseInvoice("INV-2026-27-001", Figures(), Finance, Today, Now));

        proforma.Receive("RC-1", Paid(35813, "UTR1"), Finance, Now);
        Assert.Null(proforma.RaiseInvoice("INV-2026-27-001", Figures() with { Total = 1 }, Finance, Today, Now));
        var invoice = proforma.RaiseInvoice("INV-2026-27-001", Figures(), Finance, Today, Now);
        Assert.NotNull(invoice);
        Assert.Equal(Today.AddDays(15), invoice.DueOn);
        Assert.Equal(IrnStatus.Pending, invoice.Irn);
        Assert.Equal(35813m, invoice.BalanceAfter(proforma.Received));
        Assert.Equal(InvoiceStatus.PartPaid, invoice.StatusOn(Today, proforma.Received));
        Assert.Equal(InvoiceStatus.Overdue, invoice.StatusOn(Today.AddDays(16), proforma.Received));
        Assert.Null(proforma.RaiseInvoice("INV-2026-27-002", Figures(), Finance, Today, Now));
        Assert.True(TaxInvoice.NumberFor("2026-27", 1).Length <= TaxInvoice.NumberMaxLength);

        var onCredit = New(100);
        onCredit.ApproveCredit("Buyer pays on 30-day terms", Today.AddDays(30), null, Finance, Today, Now);
        var unpaid = onCredit.RaiseInvoice("INV-2026-27-003", Figures(), Finance, Today, Now);
        Assert.Equal(InvoiceStatus.Unpaid, unpaid!.StatusOn(Today, 0));
    }

    [Fact]
    public void Credit_notes_reduce_the_balance_and_what_can_still_be_paid()
    {
        var proforma = New(50);
        Assert.Null(proforma.IssueCreditNote("CN-1", 100, Today, CreditNoteReason.BillingError, null, Finance, Now));
        proforma.Receive("RC-1", Paid(35813, "UTR1"), Finance, Now);
        var invoice = proforma.RaiseInvoice("INV-2026-27-001", Figures(), Finance, Today, Now)!;

        Assert.Null(proforma.IssueCreditNote("CN-1", 0, Today, CreditNoteReason.BillingError, null, Finance, Now));
        Assert.Null(proforma.IssueCreditNote("CN-1", 71627, Today, CreditNoteReason.BillingError, null, Finance, Now));
        Assert.Null(proforma.IssueCreditNote("CN-1", 100, Today.AddDays(-1), CreditNoteReason.BillingError, null, Finance, Now));
        Assert.NotNull(proforma.IssueCreditNote("CN-1", 3776, Today, CreditNoteReason.LodgingOrTravelNotUsed, " Lodging not used ", Finance, Now));
        Assert.Equal("Lodging not used", invoice.CreditNotes[0].Notes);
        Assert.Equal(32037m, invoice.BalanceAfter(proforma.Received));
        Assert.Equal(32037m, proforma.Outstanding);
        Assert.Equal(67850m, invoice.CreditLimit);
        Assert.Null(proforma.Receive("RC-2", Paid(32038, "UTR2"), Finance, Now));

        // Cancelled after the advance: the rest of the invoice is credited, and the advance is owed back.
        Assert.NotNull(proforma.IssueCreditNote("CN-2", 67850, Today, CreditNoteReason.AuditCancelled, null, Finance, Now));
        Assert.Equal(0m, invoice.BalanceAfter(proforma.Received));
        Assert.Equal(InvoiceStatus.Paid, invoice.StatusOn(Today.AddDays(90), proforma.Received));
        Assert.Equal(35813m, invoice.RefundDueAfter(proforma.Received));
        Assert.Equal(0m, invoice.CreditLimit);
    }

    [Fact]
    public void An_export_invoice_is_not_registered_and_a_rupee_invoice_is_registered_once()
    {
        var export = Proforma.Create(
            "PI-2026-27-002", new ProformaSubject(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Harbour Apparel Ltd", "Plant 2", "Higg FEM"),
            "USD", 71626m, 100, Today, Now);
        export.Receive("RC-1", Paid(71626, "WIRE1"), Finance, Now);
        var dollars = export.RaiseInvoice("INV-2026-27-001", Figures() with { TaxTreatment = "Export", Tax = 0, Net = 71626 }, Finance, Today, Now)!;
        Assert.Equal(IrnStatus.NotApplicable, dollars.Irn);
        Assert.False(dollars.MarkRegistered(Finance, Now));

        var proforma = New(100);
        proforma.Receive("RC-2", Paid(71626, "UTR2"), Finance, Now);
        var rupees = proforma.RaiseInvoice("INV-2026-27-002", Figures(), Finance, Today, Now)!;
        Assert.True(rupees.MarkRegistered(Finance, Now));
        Assert.Equal(IrnStatus.Registered, rupees.Irn);
        Assert.False(rupees.MarkRegistered(Finance, Now));
    }

    private static InvoiceFigures Figures() => new(60700m, 0m, 60700m, "IntraState", 18m, 10926m, 71626m, "998349", null);

    private static Proforma New(int advancePercent) => Proforma.Create(
        "PI-2026-27-001",
        new ProformaSubject(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Northloom Knits Private Limited", "Unit 1", "Sedex SMETA"),
        "INR", 71626m, advancePercent, Today, Now);

    private static PaymentDetails Paid(decimal amount, string reference) =>
        new(amount, Today, PaymentMode.Neft, reference, "Sample Bank", null);
}
