using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Commercial;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.SharedKernel.Auditing;

namespace Crm.Clients.Application.Billing;

/// <summary>
/// Raises the proforma for a signed agreement (SRS FR-FIN-01). It is used where an agreement is
/// signed, so the proforma is saved together with the signature.
/// </summary>
public sealed class ProformaIssuer(IBillingRepository billing, ICommercialRepository commercial, ClientAccess access, IAuditTrail audit)
{
    public const string EntityType = "Proforma";
    private const string Series = "PI";

    /// <summary>Adds the proforma to the unit of work. The caller saves, then calls <see cref="LogAsync"/>.</summary>
    public async Task<Proforma> IssueAsync(Agreement agreement, CancellationToken cancellationToken)
    {
        var terms = AgreementService.ReadTerms(agreement);
        var financialYear = FinancialYear.Of(access.Today);
        var number = Proforma.NumberFor(financialYear, await commercial.NextNumberAsync(Series, financialYear, cancellationToken));
        var proforma = Proforma.Create(
            number,
            new ProformaSubject(
                agreement.Id, agreement.QuotationId, agreement.CompanyId, terms.ClientLegalName, terms.Parties.Audit.FacilityName,
                terms.Parties.Audit.SchemeName),
            terms.Currency, terms.TotalAmount, agreement.AdvancePercent, access.Today, access.Now);
        billing.Add(proforma);
        return proforma;
    }

    public Task LogAsync(Proforma proforma, Agreement agreement, CancellationToken cancellationToken) =>
        audit.WriteAsync(
            new AuditRecord(
                "Create", EntityType, proforma.Number, proforma.Id,
                $"Proforma raised from {agreement.Number} for an advance of {proforma.AdvancePercent}%."),
            cancellationToken);
}
