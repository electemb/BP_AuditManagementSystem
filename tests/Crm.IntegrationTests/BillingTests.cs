using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BillingTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = QuotationsTests.Today;
    private const string Proformas = $"{Api}/proformas";
    private const string Payments = $"{Api}/payments";
    private const string Accounts = $"{Api}/bank-accounts";
    private const string Invoices = $"{Api}/invoices";

    [Fact]
    public async Task An_admin_keeps_the_bank_accounts()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);

        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Accounts)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsJsonAsync(Accounts, Rupees())).StatusCode);

        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(Accounts, new BankAccountRequest("", "", "12 34", "BAD", null, "EUR")),
            "BankName", "AccountName", "AccountNumber", "Currency");
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync(Accounts, Rupees() with { Ifsc = "BAD" }), "Ifsc");
        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(Accounts, Rupees() with { Currency = "USD", Ifsc = null, Swift = null }), "Swift");

        var created = await (await admin.PostAsJsonAsync(Accounts, Rupees() with { Ifsc = "smpl0001184" })).ReadAsync<BankAccountResponse>();
        Assert.Equal("SMPL0001184", created.Ifsc);
        var changed = await (await admin.PutAsJsonAsync($"{Accounts}/{created.Id}", Rupees() with { BankName = "Sample Bank, RS Puram branch" }))
            .ReadAsync<BankAccountResponse>();
        Assert.Equal("Sample Bank, RS Puram branch", changed.BankName);
        Assert.Contains(await (await admin.GetAsync(Accounts)).ReadAsync<BankAccountResponse[]>(), a => a.Id == created.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Accounts}/{created.Id}")).StatusCode);
        Assert.Equal("bank_accounts.not_found", await (await admin.DeleteAsync($"{Accounts}/{created.Id}")).ReadProblemCodeAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Signing_raises_the_proforma_and_finance_collects_the_advance_in_parts()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        (await admin.PostAsJsonAsync($"{Api}/rate-cards", QuotationsTests.Card())).EnsureSuccessStatusCode();
        var account = await (await admin.PostAsJsonAsync(Accounts, Rupees())).ReadAsync<BankAccountResponse>();
        var dollars = await (await admin.PostAsJsonAsync(
                Accounts, new BankAccountRequest("Sample Bank, foreign currency", "Blue Planet Assurance", "770011223344", null, "SMPLINBBXXX", "USD")))
            .ReadAsync<BankAccountResponse>();

        // Signed through the client link, with a 50% advance.
        var quotation = await QuotationsTests.SentAsync(sales, operations);
        var agreement = await (await sales.PostAsync(
                $"{Api}/quotations/{quotation.Summary.Id}/agreement", QuotationsTests.Acceptance("ESignature", "Priya Raman", Today, 50)))
            .ReadAsync<AgreementResponse>();
        Assert.Null(agreement.Proforma);
        Assert.Equal(
            "proformas.agreement_not_signed",
            await (await finance.PostAsync($"{Api}/agreements/{agreement.Summary.Id}/proforma", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        (await factory.CreateClient().PostAsJsonAsync(
            QuotationsTests.Link(agreement.ClientLinkToken!), new ClientSignatureRequest("Priya Raman", true))).EnsureSuccessStatusCode();

        var signed = await (await sales.GetAsync($"{Api}/agreements/{agreement.Summary.Id}")).ReadAsync<AgreementResponse>();
        Assert.NotNull(signed.Proforma);
        Assert.Matches(@"^PI-\d{4}-\d{2}-\d{3}$", signed.Proforma.Number);
        Assert.Equal("Unpaid", signed.Proforma.Status);
        Assert.False(signed.CanCreateProforma);
        Assert.Equal(
            "proformas.already_exists",
            await (await finance.PostAsync($"{Api}/agreements/{agreement.Summary.Id}/proforma", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var url = $"{Proformas}/{signed.Proforma.Id}";
        var proforma = await (await finance.GetAsync(url)).ReadAsync<ProformaResponse>();
        Assert.Equal(50, proforma.Summary.AdvancePercent);
        Assert.Equal(35813m, proforma.Summary.Amount);
        Assert.Equal(71626m, proforma.Amounts.Total);
        Assert.Equal(Today.AddDays(7), proforma.Summary.DueOn);
        Assert.Equal(4, proforma.Lines.Count);
        Assert.Equal("Northloom Knits Private Limited", proforma.Document.BillTo.Name);
        // Other tests add rupee accounts of their own, so only the currency is certain.
        Assert.Equal(account.Currency, proforma.PayTo?.Currency);
        Assert.Null(proforma.Clearance);
        Assert.Equal(new ProformaRights(true, true, true), proforma.Can);
        Assert.Equal(quotation.Summary.Number, proforma.Links.QuotationNumber);
        Assert.Equal(new ProformaRights(false, false, false), (await (await sales.GetAsync(url)).ReadAsync<ProformaResponse>()).Can);

        // Only Finance changes anything.
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PutAsJsonAsync($"{url}/advance", new AdvanceRequest(40, Today.AddDays(5)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync(Payments, Payment(signed.Proforma.Id, 100, "UTR-ADMIN", account.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync($"{Payments}/options")).StatusCode);

        await EnrollmentsTests.AssertFieldAsync(await finance.PutAsJsonAsync($"{url}/advance", new AdvanceRequest(0, null)), "AdvancePercent", "DueOn");
        await EnrollmentsTests.AssertFieldAsync(await finance.PutAsJsonAsync($"{url}/advance", new AdvanceRequest(40, Today.AddDays(-3))), "dueOn");
        var edited = await (await finance.PutAsJsonAsync($"{url}/advance", new AdvanceRequest(40, Today.AddDays(10)))).ReadAsync<ProformaResponse>();
        Assert.Equal(28650m, edited.Summary.Amount);
        Assert.Equal(Today.AddDays(10), edited.Summary.DueOn);

        var options = await (await finance.GetAsync($"{Payments}/options")).ReadAsync<PaymentOptionsResponse>();
        var payable = options.Proformas.Single(p => p.Id == signed.Proforma.Id);
        Assert.Equal(28650m, payable.Due);
        Assert.Equal(71626m, payable.Outstanding);
        Assert.True(payable.AwaitingAdvance);
        Assert.Equal(["Neft", "Rtgs", "Upi", "Cheque", "Wire"], options.Modes);
        Assert.Contains(options.BankAccounts, a => a.Id == account.Id);

        // What a payment must carry.
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsync(Payments, new MultipartFormDataContent { { new StringContent("x"), "mode" } }),
            "proformaId", "amount", "receivedOn", "mode", "reference", "bankAccountId");
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsync(Payments, Payment(signed.Proforma.Id, 71627, "UTR-TOO-MUCH", dollars.Id, Today.AddDays(1), "advice.exe")),
            "amount", "receivedOn", "bankAccountId", "file");

        var reference = $"UTR{Guid.NewGuid():N}"[..20];
        var first = await (await finance.PostAsync(Payments, Payment(signed.Proforma.Id, 10000, reference, account.Id, fileName: "advice.pdf")))
            .ReadAsync<PaymentResponse>();
        Assert.Matches(@"^RC-\d{4}-\d{2}-\d{3}$", first.Number);
        Assert.Equal("Neft", first.Mode);
        Assert.Equal("Sample Bank, Peelamedu branch", first.BankAccount);
        Assert.Equal("advice.pdf", first.AdviceFileName);
        Assert.Equal("Northloom Knits Private Limited", first.CompanyLegalName);
        var advice = await sales.GetAsync($"{Payments}/{first.Id}/file");
        Assert.Equal("%PDF-test", await advice.Content.ReadAsStringAsync());
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsync(Payments, Payment(signed.Proforma.Id, 100, reference.ToLowerInvariant(), account.Id)), "reference");

        var part = await (await finance.GetAsync(url)).ReadAsync<ProformaResponse>();
        Assert.Equal("PartPaid", part.Summary.Status);
        Assert.Equal(18650m, part.AdvanceDue);
        Assert.False(part.Can.EditAdvance);
        Assert.Null(part.Clearance);
        Assert.Equal(
            "proformas.advance_locked",
            await (await finance.PutAsJsonAsync($"{url}/advance", new AdvanceRequest(30, Today.AddDays(10)))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        (await finance.PostAsync(Payments, Payment(signed.Proforma.Id, 18650, $"UTR{Guid.NewGuid():N}"[..20], account.Id, mode: "Upi"))).EnsureSuccessStatusCode();
        var paid = await (await finance.GetAsync(url)).ReadAsync<ProformaResponse>();
        Assert.Equal("Paid", paid.Summary.Status);
        Assert.Equal("AdvanceReceived", paid.Clearance);
        Assert.Equal(2, paid.Payments.Count);
        Assert.Equal(42976m, paid.Outstanding);
        Assert.True(paid.Can.RecordPayment);
        Assert.False(paid.Can.ApproveCredit);
        Assert.Equal(
            "proformas.credit_not_allowed",
            await (await finance.PostAsync($"{url}/credit-exception", Credit(Today.AddDays(20), "Not needed now"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The lists.
        var list = await (await admin.GetAsync(Proformas)).ReadAsync<ProformaListResponse>();
        var row = list.Items.Single(p => p.Id == signed.Proforma.Id);
        Assert.Equal(28650m, row.Received);
        Assert.Equal("Paid", row.Status);
        Assert.False(list.CanRecord);
        var receipts = await (await admin.GetAsync(Payments)).ReadAsync<PaymentListResponse>();
        Assert.Equal(2, receipts.Items.Count(p => p.ProformaId == signed.Proforma.Id));
        Assert.False(receipts.CanRecord);
        Assert.True((await (await finance.GetAsync(Payments)).ReadAsync<PaymentListResponse>()).CanRecord);
        Assert.Equal(
            "Paid", (await (await sales.GetAsync($"{Api}/agreements/{agreement.Summary.Id}")).ReadAsync<AgreementResponse>()).Proforma!.Status);
    }

    [Fact]
    public async Task A_signed_copy_raises_the_proforma_and_a_credit_exception_clears_the_audit()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        (await admin.PostAsJsonAsync($"{Api}/rate-cards", QuotationsTests.Card())).EnsureSuccessStatusCode();

        var quotation = await QuotationsTests.SentAsync(sales, operations);
        var agreement = await (await sales.PostAsync(
                $"{Api}/quotations/{quotation.Summary.Id}/agreement", QuotationsTests.Acceptance("SignedCopy", "Priya Raman", Today, 100, "signed.pdf")))
            .ReadAsync<AgreementResponse>();
        Assert.NotNull(agreement.Proforma);
        var url = $"{Proformas}/{agreement.Proforma.Id}";
        var proforma = await (await finance.GetAsync(url)).ReadAsync<ProformaResponse>();
        Assert.Equal(71626m, proforma.Summary.Amount);

        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"{url}/credit-exception", Credit(Today.AddDays(20), "Buyer pays later"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsync($"{url}/credit-exception", Credit(Today.AddDays(-1), "no", "po.exe")), "payBy", "reason", "file");
        var cleared = await (await finance.PostAsync($"{url}/credit-exception", Credit(Today.AddDays(20), "Buyer pays on 30-day terms", "po.pdf")))
            .ReadAsync<ProformaResponse>();
        Assert.Equal("CreditException", cleared.Clearance);
        Assert.Equal("Unpaid", cleared.Summary.Status);
        Assert.True(cleared.Summary.HasCreditException);
        Assert.Equal(71626m, cleared.CreditException!.Amount);
        Assert.Equal("Approved", cleared.CreditException.Status);
        Assert.Equal("po.pdf", cleared.CreditException.FileName);
        Assert.False(cleared.Can.ApproveCredit);
        Assert.False(cleared.Can.EditAdvance);
        Assert.Equal(
            "proformas.advance_locked",
            await (await finance.PutAsJsonAsync($"{url}/advance", new AdvanceRequest(50, Today.AddDays(10)))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("%PDF-test", await (await admin.GetAsync($"{url}/credit-exception/file")).Content.ReadAsStringAsync());
        Assert.Equal(
            "proformas.credit_not_allowed",
            await (await finance.PostAsync($"{url}/credit-exception", Credit(Today.AddDays(20), "Once more"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var list = await (await finance.GetAsync(Proformas)).ReadAsync<ProformaListResponse>();
        Assert.Contains(list.CreditExceptions, c => c.ProformaId == agreement.Proforma.Id);
        Assert.True(list.CanRecord);
        Assert.True(list.CanApproveCredit);
        var options = await (await finance.GetAsync($"{Payments}/options")).ReadAsync<PaymentOptionsResponse>();
        Assert.False(options.Proformas.Single(p => p.Id == agreement.Proforma.Id).AwaitingAdvance);
    }

    [Fact]
    public async Task Finance_raises_the_tax_invoice_credits_it_and_sees_what_is_outstanding()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        (await admin.PostAsJsonAsync($"{Api}/rate-cards", QuotationsTests.Card())).EnsureSuccessStatusCode();
        var account = await (await admin.PostAsJsonAsync(Accounts, Rupees())).ReadAsync<BankAccountResponse>();

        var quotation = await QuotationsTests.SentAsync(sales, operations);
        var agreement = await (await sales.PostAsync(
                $"{Api}/quotations/{quotation.Summary.Id}/agreement", QuotationsTests.Acceptance("SignedCopy", "Priya Raman", Today, 50, "signed.pdf")))
            .ReadAsync<AgreementResponse>();
        var proformaId = agreement.Proforma!.Id;
        var create = new CreateInvoiceRequest(proformaId);

        // Not before the advance is in.
        Assert.Equal("invoices.not_ready", await (await finance.PostAsJsonAsync(Invoices, create)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var waiting = await (await finance.GetAsync($"{Proformas}/{proformaId}")).ReadAsync<ProformaResponse>();
        Assert.False(waiting.Can.CreateInvoice);
        Assert.False(waiting.Summary.ReadyToInvoice);
        (await finance.PostAsync(Payments, Payment(proformaId, 35813, $"UTR{Guid.NewGuid():N}"[..20], account.Id))).EnsureSuccessStatusCode();
        var ready = await (await finance.GetAsync($"{Proformas}/{proformaId}")).ReadAsync<ProformaResponse>();
        Assert.True(ready.Can.CreateInvoice);
        Assert.True(ready.Summary.ReadyToInvoice);
        Assert.Contains((await (await finance.GetAsync(Invoices)).ReadAsync<InvoiceListResponse>()).Candidates, c => c.ProformaId == proformaId);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Invoices, create)).StatusCode);
        var invoice = await (await finance.PostAsJsonAsync(Invoices, create)).ReadAsync<InvoiceResponse>();
        Assert.Matches(@"^INV-\d{4}-\d{2}-\d{3}$", invoice.Summary.Number);
        Assert.Equal(Today, invoice.Summary.IssuedOn);
        Assert.Equal(Today.AddDays(15), invoice.Summary.DueOn);
        Assert.Equal("IntraState", invoice.Summary.TaxTreatment);
        Assert.Equal(new QuotationAmounts(60700, 0, 60700, new QuotationTax("IntraState", 18), 10926, 71626), invoice.Amounts);
        Assert.Equal(35813m, invoice.Received);
        Assert.Equal(35813m, invoice.Summary.Balance);
        Assert.Equal("PartPaid", invoice.Summary.Status);
        Assert.Equal("Pending", invoice.Irn);
        Assert.Null(invoice.LutNumber);
        Assert.Equal(4, invoice.Lines.Count);
        Assert.Single(invoice.Payments);
        Assert.Equal("Northloom Knits Private Limited", invoice.Document.BillTo.Name);
        Assert.Equal(new InvoiceRights(true, true, true), invoice.Can);
        Assert.Equal("invoices.already_exists", await (await finance.PostAsJsonAsync(Invoices, create)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var url = $"{Invoices}/{invoice.Summary.Id}";
        Assert.Equal(new InvoiceRights(false, false, false), (await (await sales.GetAsync(url)).ReadAsync<InvoiceResponse>()).Can);
        var linked = await (await finance.GetAsync($"{Proformas}/{proformaId}")).ReadAsync<ProformaResponse>();
        Assert.Equal(invoice.Summary.Id, linked.Summary.InvoiceId);
        Assert.False(linked.Can.CreateInvoice);

        // E-invoice registration is recorded once.
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"{url}/irn", null)).StatusCode);
        Assert.Equal("Registered", (await (await finance.PostAsync($"{url}/irn", null)).ReadAsync<InvoiceResponse>()).Irn);
        Assert.Equal("invoices.irn_not_pending", await (await finance.PostAsync($"{url}/irn", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Credit notes.
        var notes = $"{url}/credit-notes";
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsJsonAsync(notes, new CreditNoteRequest(100, Today, "BillingError", null))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsJsonAsync(notes, new CreditNoteRequest(0, null, "Whim", null)), "Amount", "IssuedOn", "Reason");
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsJsonAsync(notes, new CreditNoteRequest(71627, Today.AddDays(1), "BillingError", null)), "amount", "issuedOn");
        var credited = await (await finance.PostAsJsonAsync(notes, new CreditNoteRequest(3776, Today, "LodgingOrTravelNotUsed", "Lodging not used")))
            .ReadAsync<InvoiceResponse>();
        var note = Assert.Single(credited.CreditNotes);
        Assert.Matches(@"^CN-\d{4}-\d{2}-\d{3}$", note.Number);
        Assert.Equal(3776m, credited.Credited);
        Assert.Equal(32037m, credited.Summary.Balance);
        Assert.Equal(67850m, credited.CreditLimit);
        Assert.Equal(0m, credited.RefundDue);

        // A payment cannot go beyond the balance after the credit note.
        await EnrollmentsTests.AssertFieldAsync(
            await finance.PostAsync(Payments, Payment(proformaId, 32038, $"UTR{Guid.NewGuid():N}"[..20], account.Id)), "amount");

        // What is outstanding, then paid off.
        var owed = (await (await admin.GetAsync($"{Invoices}/outstanding")).ReadAsync<OutstandingRow[]>())
            .Single(r => r.CompanyId == invoice.Summary.CompanyId);
        Assert.Equal("INR", owed.Currency);
        Assert.Equal([32037m, 0m, 0m, 0m, 0m], owed.Buckets);
        Assert.Equal(32037m, owed.Total);
        (await finance.PostAsync(Payments, Payment(proformaId, 32037, $"UTR{Guid.NewGuid():N}"[..20], account.Id))).EnsureSuccessStatusCode();
        var settled = await (await finance.GetAsync(url)).ReadAsync<InvoiceResponse>();
        Assert.Equal("Paid", settled.Summary.Status);
        Assert.Equal(0m, settled.Summary.Balance);
        Assert.False(settled.Can.RecordPayment);
        Assert.DoesNotContain(
            await (await admin.GetAsync($"{Invoices}/outstanding")).ReadAsync<OutstandingRow[]>(), r => r.CompanyId == invoice.Summary.CompanyId);

        var list = await (await admin.GetAsync(Invoices)).ReadAsync<InvoiceListResponse>();
        Assert.Contains(list.Items, i => i.Id == invoice.Summary.Id && i.Status == "Paid");
        Assert.Contains(list.CreditNotes, c => c.Id == note.Id && c.InvoiceNumber == invoice.Summary.Number);
        Assert.DoesNotContain(list.Candidates, c => c.ProformaId == proformaId);
        Assert.False(list.CanCreate);
        Assert.Equal("invoices.not_found", await (await finance.GetAsync($"{Invoices}/{Guid.NewGuid()}")).ReadProblemCodeAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Billing_is_closed_to_roles_without_the_permission()
    {
        var (reviewer, _) = await factory.SignedInAsync(RoleNames.Reviewer);

        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync(Proformas)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync(Payments)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync(Invoices)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync($"{Invoices}/outstanding")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync($"{Proformas}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Proformas)).StatusCode);
    }

    internal static BankAccountRequest Rupees() =>
        new("Sample Bank, Peelamedu branch", "Blue Planet Assurance", "50100223318", "SMPL0001184", null, "INR");

    internal static MultipartFormDataContent Payment(
        Guid proformaId, decimal amount, string reference, Guid accountId, DateOnly? on = null, string? fileName = null, string mode = "Neft")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(proformaId.ToString()), "proformaId" },
            { new StringContent(amount.ToString(CultureInfo.InvariantCulture)), "amount" },
            { new StringContent((on ?? Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), "receivedOn" },
            { new StringContent(mode), "mode" },
            { new StringContent(reference), "reference" },
            { new StringContent(accountId.ToString()), "bankAccountId" },
        };
        AddFile(form, fileName);
        return form;
    }

    private static MultipartFormDataContent Credit(DateOnly payBy, string reason, string? fileName = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(payBy.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), "payBy" },
            { new StringContent(reason), "reason" },
        };
        AddFile(form, fileName);
        return form;
    }

    private static void AddFile(MultipartFormDataContent form, string? fileName)
    {
        if (fileName is null)
        {
            return;
        }

        var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
    }
}
