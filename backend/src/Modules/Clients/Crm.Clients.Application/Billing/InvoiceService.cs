using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Commercial;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Billing;

/// <summary>
/// Tax invoices, the credit notes against them and what clients still owe (SRS FR-FIN-04 to 06).
/// An invoice is raised from a proforma and everything received on the proforma counts against it.
/// </summary>
public sealed class InvoiceService(
    IBillingRepository billing,
    IAgreementRepository agreements,
    IQuotationRepository quotations,
    ICommercialRepository commercial,
    RateCardService settings,
    BillingService proformas,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IAuditTrail audit)
{
    private const string EntityType = "Tax invoice";
    private const string CreditNoteEntity = "Credit note";
    private const string Series = "INV";
    private const string CreditNoteSeries = "CN";
    private static readonly int[] BucketEnds = [0, 30, 60, 90];

    public async Task<InvoiceListResponse> ListAsync(CancellationToken cancellationToken)
    {
        var all = await billing.ListAsync(cancellationToken);
        var names = await proformas.NamesAsync(all, cancellationToken);
        var invoiced = all.Where(p => p.Invoice is not null).OrderByDescending(p => p.Invoice!.CreatedAt).ToList();
        return new InvoiceListResponse(
            [.. invoiced.Select(p => ToListItem(p, names))],
            [
                .. invoiced.SelectMany(p => p.Invoice!.CreditNotes.Select(c => ToResponse(c, p, names)))
                    .OrderByDescending(c => c.IssuedOn).ThenByDescending(c => c.Number),
            ],
            [
                .. all.Where(p => p.Invoice is null && p.Clearance is not null).Select(p => new InvoiceCandidate(
                    p.Id, p.Number, CompanyName(p, names), p.FacilityName, p.Currency, p.TotalAmount)),
            ],
            await proformas.MayAsync(Permissions.Billing.Create, cancellationToken),
            await proformas.MayAsync(Permissions.Billing.Update, cancellationToken));
    }

    public async Task<Result<InvoiceResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindByInvoiceAsync(id, cancellationToken);
        return proforma is null ? ClientsErrors.InvoiceNotFound : await ToResponseAsync(proforma, cancellationToken);
    }

    /// <summary>Raises the tax invoice for a proforma. The number is final and the invoice cannot be deleted.</summary>
    public async Task<Result<InvoiceResponse>> CreateAsync(Guid proformaId, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindAsync(proformaId, cancellationToken);
        if (proforma is null)
        {
            return ClientsErrors.ProformaNotFound;
        }

        if (proforma.Invoice is { } existing)
        {
            return ClientsErrors.InvoiceExists(existing.Number);
        }

        if (proforma.Clearance is null)
        {
            return ClientsErrors.InvoiceNotReady;
        }

        var quotation = (await quotations.FindManyAsync([proforma.QuotationId], cancellationToken)).Single();
        var profile = await settings.CurrentProfileAsync(cancellationToken);
        var export = quotation.TaxTreatment == TaxTreatment.Export;
        var financialYear = FinancialYear.Of(access.Today);
        var number = TaxInvoice.NumberFor(financialYear, await commercial.NextNumberAsync(Series, financialYear, cancellationToken));
        var invoice = proforma.RaiseInvoice(
            number,
            new InvoiceFigures(
                quotation.Subtotal, quotation.DiscountPercent, quotation.Net, quotation.TaxTreatment.ToString(), quotation.TaxRatePercent,
                quotation.Tax, quotation.Total, profile.SacCode, export && profile.LutNumber.Length > 0 ? profile.LutNumber : null),
            access.UserId, access.Today, access.Now)
            ?? throw new InvalidOperationException($"{proforma.Number} refused an invoice that had passed the checks.");

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Create", EntityType, invoice.Number, invoice.Id,
                $"Tax invoice created from {proforma.Number} for {BillingService.Money(invoice.TotalAmount, proforma.Currency)}."),
            cancellationToken);
        return await ToResponseAsync(proforma, cancellationToken);
    }

    public async Task<Result<InvoiceResponse>> IssueCreditNoteAsync(Guid id, CreditNoteRequest request, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindByInvoiceAsync(id, cancellationToken);
        if (proforma?.Invoice is not { } invoice)
        {
            return ClientsErrors.InvoiceNotFound;
        }

        var issuedOn = request.IssuedOn!.Value;
        Dictionary<string, string[]> errors = [];
        if (request.Amount > invoice.CreditLimit)
        {
            errors["amount"] = invoice.CreditLimit == 0
                ? ["This invoice is already credited in full."]
                : [$"This is more than the {BillingService.Money(invoice.CreditLimit, proforma.Currency)} left on the invoice."];
        }

        if (issuedOn > access.Today)
        {
            errors["issuedOn"] = ["The date cannot be in the future."];
        }
        else if (issuedOn < invoice.IssuedOn)
        {
            errors["issuedOn"] = ["The date cannot be before the invoice date."];
        }

        if (errors.Count > 0)
        {
            return Error.Validation("credit_notes.invalid", "Check the marked fields.", errors);
        }

        var financialYear = FinancialYear.Of(issuedOn);
        var number = CreditNote.NumberFor(financialYear, await commercial.NextNumberAsync(CreditNoteSeries, financialYear, cancellationToken));
        var note = proforma.IssueCreditNote(
            number, request.Amount, issuedOn, Enum.Parse<CreditNoteReason>(request.Reason), request.Notes, access.UserId, access.Now)
            ?? throw new InvalidOperationException($"{invoice.Number} refused a credit note that had passed the checks.");

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Create", CreditNoteEntity, note.Number, note.Id,
                $"Credit note for {BillingService.Money(note.Amount, proforma.Currency)} against {invoice.Number}.", note.Notes),
            cancellationToken);
        return await ToResponseAsync(proforma, cancellationToken);
    }

    /// <summary>Records that the invoice has been registered on the e-invoice portal. Nothing is sent to the portal from here.</summary>
    public async Task<Result<InvoiceResponse>> MarkRegisteredAsync(Guid id, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindByInvoiceAsync(id, cancellationToken);
        if (proforma?.Invoice is not { } invoice)
        {
            return ClientsErrors.InvoiceNotFound;
        }

        if (!invoice.MarkRegistered(access.UserId, access.Now))
        {
            return ClientsErrors.IrnNotPending;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, invoice.Number, invoice.Id, "E-invoice marked as registered."), cancellationToken);
        return await ToResponseAsync(proforma, cancellationToken);
    }

    /// <summary>What each client still owes on tax invoices, by days past the due date. Rupees and dollars are kept apart.</summary>
    public async Task<IReadOnlyList<OutstandingRow>> OutstandingAsync(CancellationToken cancellationToken)
    {
        var owing = (await billing.ListAsync(cancellationToken))
            .Where(p => p.Invoice is not null && p.Invoice.BalanceAfter(p.Received) > 0)
            .ToList();
        var names = await proformas.NamesAsync(owing, cancellationToken);
        return
        [
            .. owing.GroupBy(p => (p.CompanyId, p.Currency))
                .Select(group =>
                {
                    var buckets = new decimal[BucketEnds.Length + 1];
                    foreach (var proforma in group)
                    {
                        var daysLate = access.Today.DayNumber - proforma.Invoice!.DueOn.DayNumber;
                        var bucket = Array.FindIndex(BucketEnds, end => daysLate <= end);
                        buckets[bucket < 0 ? BucketEnds.Length : bucket] += proforma.Invoice.BalanceAfter(proforma.Received);
                    }

                    return new OutstandingRow(group.Key.CompanyId, CompanyName(group.First(), names), group.Key.Currency, buckets, buckets.Sum());
                })
                .OrderByDescending(row => row.Total),
        ];
    }

    private static string CompanyName(Proforma proforma, BillingService.BillingNames names) =>
        names.Companies.GetValueOrDefault(proforma.CompanyId, proforma.ClientLegalName);

    private static InvoiceListItem ToListItem(Proforma proforma, BillingService.BillingNames names)
    {
        var invoice = proforma.Invoice!;
        return new InvoiceListItem(
            invoice.Id, invoice.Number, proforma.Id, proforma.Number, proforma.CompanyId, CompanyName(proforma, names), proforma.FacilityName,
            proforma.SchemeName, invoice.IssuedOn, invoice.DueOn, invoice.TaxTreatment, proforma.Currency, invoice.TaxAmount,
            invoice.TotalAmount, invoice.BalanceAfter(proforma.Received), invoice.StatusOn(names.Today, proforma.Received).ToString());
    }

    private static CreditNoteResponse ToResponse(CreditNote note, Proforma proforma, BillingService.BillingNames names) => new(
        note.Id, note.Number, proforma.Invoice!.Id, proforma.Invoice.Number, CompanyName(proforma, names), note.IssuedOn, note.Reason.ToString(),
        note.Notes, proforma.Currency, note.Amount, names.Users.GetValueOrDefault(note.CreatedBy));

    private async Task<InvoiceResponse> ToResponseAsync(Proforma proforma, CancellationToken cancellationToken)
    {
        var invoice = proforma.Invoice!;
        var agreement = await agreements.FindAsync(proforma.AgreementId, cancellationToken)
            ?? throw new InvalidOperationException($"Proforma {proforma.Number} has no agreement.");
        var quotation = (await quotations.FindManyAsync([proforma.QuotationId], cancellationToken)).Single();
        var names = await proformas.NamesAsync([proforma], cancellationToken);
        var accounts = await billing.ListBankAccountsAsync(cancellationToken);
        var mayChange = await proformas.MayAsync(Permissions.Billing.Update, cancellationToken);
        var balance = invoice.BalanceAfter(proforma.Received);
        return new InvoiceResponse(
            ToListItem(proforma, names),
            proforma.ClientLegalName,
            AgreementService.ReadTerms(agreement).Parties with { SacCode = invoice.SacCode },
            QuotationService.LinesOf(quotation),
            new QuotationAmounts(
                invoice.Subtotal, invoice.Subtotal - invoice.NetAmount, invoice.NetAmount,
                new QuotationTax(invoice.TaxTreatment, invoice.TaxRatePercent), invoice.TaxAmount, invoice.TotalAmount),
            invoice.DiscountPercent,
            invoice.LutNumber,
            accounts.FirstOrDefault(a => a.Currency == proforma.Currency) is { } account ? BankAccountService.ToResponse(account) : null,
            proforma.Received,
            invoice.Credited,
            invoice.RefundDueAfter(proforma.Received),
            invoice.Irn.ToString(),
            invoice.CreditLimit,
            [.. proforma.Payments.OrderByDescending(p => p.ReceivedOn).ThenByDescending(p => p.Number).Select(p => BillingService.ToResponse(p, proforma, names))],
            [.. invoice.CreditNotes.OrderByDescending(c => c.IssuedOn).ThenByDescending(c => c.Number).Select(c => ToResponse(c, proforma, names))],
            new InvoiceLinks(proforma.Id, proforma.Number, quotation.Id, quotation.Number),
            new InvoiceRights(
                CreditNote: mayChange && invoice.CreditLimit > 0,
                RecordPayment: balance > 0 && await proformas.MayAsync(Permissions.Billing.Create, cancellationToken),
                RegisterIrn: mayChange && invoice.Irn == IrnStatus.Pending));
    }
}
