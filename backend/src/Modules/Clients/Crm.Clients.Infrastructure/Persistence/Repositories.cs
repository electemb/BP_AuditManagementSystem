using Crm.Clients.Application.Abstractions;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Leads;
using Crm.Clients.Domain.Privacy;
using Crm.Clients.Domain.Research;
using Microsoft.EntityFrameworkCore;

namespace Crm.Clients.Infrastructure.Persistence;

internal sealed class LeadRepository(ClientsDbContext db) : ILeadRepository
{
    public void Add(Lead lead) => db.Leads.Add(lead);

    public void Remove(Lead lead) => db.Leads.Remove(lead);

    public Task<Lead?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Leads.Include(l => l.Activities).SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Lead>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Leads.Where(l => ids.Contains(l.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Lead>> ListAsync(Guid? ownerId, CancellationToken cancellationToken) =>
        await db.Leads.AsNoTracking()
            .Where(l => ownerId == null || l.OwnerId == ownerId)
            .OrderBy(l => l.NextFollowUpOn).ThenBy(l => l.BusinessName)
            .ToListAsync(cancellationToken);
}

internal sealed class CompanyRepository(ClientsDbContext db) : ICompanyRepository
{
    public void Add(Company company) => db.Companies.Add(company);

    public void Remove(Company company) => db.Companies.Remove(company);

    public Task<Company?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Companies.Include(c => c.Contacts).Include(c => c.KycDocuments).AsSplitQuery()
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking().Include(c => c.KycDocuments).OrderBy(c => c.TradeName).ToListAsync(cancellationToken);

    public Task<Company?> FindByTaxIdAsync(string taxId, CancellationToken cancellationToken) =>
        db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.TaxId == taxId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetTradeNamesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        ids.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Companies.AsNoTracking().Where(c => ids.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.TradeName, cancellationToken);
}

internal sealed class FacilityRepository(ClientsDbContext db) : IFacilityRepository
{
    public void Add(Facility facility) => db.Facilities.Add(facility);

    public void Remove(Facility facility) => db.Facilities.Remove(facility);

    public Task<Facility?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Facilities.SingleOrDefaultAsync(f => f.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Facility>> ListAsync(Guid? companyId, CancellationToken cancellationToken) =>
        await db.Facilities.AsNoTracking()
            .Where(f => companyId == null || f.CompanyId == companyId)
            .OrderBy(f => f.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountByCompanyAsync(CancellationToken cancellationToken) =>
        await db.Facilities.GroupBy(f => f.CompanyId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        ids.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Facilities.AsNoTracking().Where(f => ids.Contains(f.Id))
                .ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken);

    public Task<Facility?> FindByPortalIdAsync(string schemeCode, string value, CancellationToken cancellationToken) =>
        db.Facilities.AsNoTracking()
            .FirstOrDefaultAsync(f => f.PortalIds.Any(p => p.SchemeCode == schemeCode && p.Value == value), cancellationToken);
}

internal sealed class EnrollmentRepository(ClientsDbContext db) : IEnrollmentRepository
{
    private static readonly EnrollmentStatus[] Decided = [EnrollmentStatus.Approved, EnrollmentStatus.Rejected];

    public void Add(Enrollment enrollment) => db.Enrollments.Add(enrollment);

    public void Remove(Enrollment enrollment) => db.Enrollments.Remove(enrollment);

    public Task<Enrollment?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Enrollments.Include(e => e.History).SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Enrollment>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Enrollments.AsNoTracking().Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Enrollment>> ListAsync(Guid? companyId, CancellationToken cancellationToken) =>
        await db.Enrollments.AsNoTracking()
            .Where(e => companyId == null || e.CompanyId == companyId || e.PayingCompanyId == companyId)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Enrollment>> ListApprovedAsync(CancellationToken cancellationToken) =>
        await db.Enrollments.AsNoTracking().Where(e => e.Status == EnrollmentStatus.Approved)
            .OrderByDescending(e => e.CreatedAt).ToListAsync(cancellationToken);

    public Task<Enrollment?> FindOpenAsync(Guid facilityId, string schemeCode, CancellationToken cancellationToken) =>
        db.Enrollments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.FacilityId == facilityId && e.SchemeCode == schemeCode && !Decided.Contains(e.Status), cancellationToken);

    public Task<int> CountForFacilityAsync(Guid facilityId, CancellationToken cancellationToken) =>
        db.Enrollments.CountAsync(e => e.FacilityId == facilityId, cancellationToken);

    public Task<int> CountForCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Enrollments.CountAsync(e => e.CompanyId == companyId || e.PayingCompanyId == companyId, cancellationToken);

    public async Task<string> NextNumberAsync(int year, CancellationToken cancellationToken)
    {
        // One statement, so two people saving at the same moment cannot get the same number.
        var next = await db.Database
            .SqlQuery<int>($"""
                INSERT INTO crm.enrollment_counters (year, last_number) VALUES ({year}, 1)
                ON CONFLICT (year) DO UPDATE SET last_number = crm.enrollment_counters.last_number + 1
                RETURNING last_number AS "Value"
                """)
            .ToListAsync(cancellationToken);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"ENR-{year}-{next[0]:D4}");
    }

    public void AddConsent(ConsentRecord consent) => db.Consents.Add(consent);

    public async Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(Guid companyId, CancellationToken cancellationToken) =>
        await db.Consents.AsNoTracking().Where(c => c.CompanyId == companyId)
            .OrderByDescending(c => c.GrantedAt).ThenBy(c => c.Purpose)
            .ToListAsync(cancellationToken);

    public void AddLink(EnrollmentLink link) => db.EnrollmentLinks.Add(link);

    public Task<EnrollmentLink?> FindLinkAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.EnrollmentLinks.SingleOrDefaultAsync(l => l.TokenHash == tokenHash, cancellationToken);
}

internal sealed class ResearchRepository(ClientsDbContext db) : IResearchRepository
{
    public void Add(ResearchFile file) => db.ResearchFiles.Add(file);

    public Task<ResearchFile?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.ResearchFiles.Include(f => f.Checks).SingleOrDefaultAsync(f => f.Id == id, cancellationToken);

    public Task<ResearchFile?> FindByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken) =>
        db.ResearchFiles.AsNoTracking().Include(f => f.Checks).SingleOrDefaultAsync(f => f.EnrollmentId == enrollmentId, cancellationToken);

    public async Task<IReadOnlyList<ResearchFile>> ListAsync(CancellationToken cancellationToken) =>
        await db.ResearchFiles.AsNoTracking().Include(f => f.Checks).OrderByDescending(f => f.StartedAt).ToListAsync(cancellationToken);
}

internal sealed class CommercialRepository(ClientsDbContext db) : ICommercialRepository
{
    public Task<BusinessProfile?> FindProfileAsync(CancellationToken cancellationToken) =>
        db.BusinessProfiles.SingleOrDefaultAsync(p => p.Id == BusinessProfile.SingleId, cancellationToken);

    public void Add(BusinessProfile profile) => db.BusinessProfiles.Add(profile);

    public void Add(RateCard card) => db.RateCards.Add(card);

    public void Remove(RateCard card) => db.RateCards.Remove(card);

    public Task<RateCard?> FindRateCardAsync(Guid id, CancellationToken cancellationToken) =>
        db.RateCards.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RateCard>> ListRateCardsAsync(CancellationToken cancellationToken) =>
        await db.RateCards.AsNoTracking().OrderBy(c => c.SchemeCode).ThenBy(c => c.Region).ThenByDescending(c => c.ValidFrom)
            .ToListAsync(cancellationToken);

    public async Task<int> NextNumberAsync(string series, string financialYear, CancellationToken cancellationToken)
    {
        // One statement, so two people saving at the same moment cannot get the same number.
        var next = await db.Database
            .SqlQuery<int>($"""
                INSERT INTO crm.document_counters (series, financial_year, last_number) VALUES ({series}, {financialYear}, 1)
                ON CONFLICT (series, financial_year) DO UPDATE SET last_number = crm.document_counters.last_number + 1
                RETURNING last_number AS "Value"
                """)
            .ToListAsync(cancellationToken);
        return next[0];
    }
}

internal sealed class QuotationRepository(ClientsDbContext db) : IQuotationRepository
{
    public void Add(Quotation quotation) => db.Quotations.Add(quotation);

    public void Remove(Quotation quotation) => db.Quotations.Remove(quotation);

    public Task<Quotation?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Quotations.Include(q => q.Lines).Include(q => q.Revisions).AsSplitQuery()
            .SingleOrDefaultAsync(q => q.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Quotation>> ListAsync(Guid? ownerId, CancellationToken cancellationToken) =>
        await db.Quotations.AsNoTracking().Include(q => q.Lines)
            .Where(q => ownerId == null || q.OwnerId == ownerId)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Quotation>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Quotations.AsNoTracking().Include(q => q.Lines).Where(q => ids.Contains(q.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Quotation>> LiveByEnrollmentAsync(
        IReadOnlyCollection<Guid>? enrollmentIds, CancellationToken cancellationToken)
    {
        var live = await db.Quotations.AsNoTracking()
            .Where(q => q.Status != QuotationStatus.Rejected && (enrollmentIds == null || enrollmentIds.Contains(q.EnrollmentId)))
            .OrderBy(q => q.CreatedAt)
            .ToListAsync(cancellationToken);
        return live.GroupBy(q => q.EnrollmentId).ToDictionary(g => g.Key, g => g.Last());
    }
}

internal sealed class AgreementRepository(ClientsDbContext db) : IAgreementRepository
{
    public void Add(Agreement agreement) => db.Agreements.Add(agreement);

    public Task<Agreement?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Agreements.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Agreement?> FindCurrentAsync(Guid quotationId, CancellationToken cancellationToken) =>
        db.Agreements.OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(a => a.QuotationId == quotationId && a.Status != AgreementStatus.Withdrawn, cancellationToken);

    public Task<Agreement?> FindByLinkAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.Agreements.SingleOrDefaultAsync(a => a.LinkTokenHash == tokenHash, cancellationToken);

    public async Task<IReadOnlyList<Agreement>> ListAsync(CancellationToken cancellationToken) =>
        await db.Agreements.AsNoTracking().OrderByDescending(a => a.CreatedAt).ToListAsync(cancellationToken);
}

internal sealed class BillingRepository(ClientsDbContext db) : IBillingRepository
{
    public void Add(Proforma proforma) => db.Proformas.Add(proforma);

    public Task<Proforma?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Proformas.Include(p => p.Payments).Include(p => p.Credit).Include(p => p.Invoice!.CreditNotes).SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Proforma?> FindByAgreementAsync(Guid agreementId, CancellationToken cancellationToken) =>
        db.Proformas.AsNoTracking().Include(p => p.Payments).Include(p => p.Credit).Include(p => p.Invoice!.CreditNotes)
            .SingleOrDefaultAsync(p => p.AgreementId == agreementId, cancellationToken);

    public Task<Proforma?> FindByPaymentAsync(Guid paymentId, CancellationToken cancellationToken) =>
        db.Proformas.AsNoTracking().Include(p => p.Payments).Include(p => p.Credit).Include(p => p.Invoice!.CreditNotes)
            .SingleOrDefaultAsync(p => p.Payments.Any(x => x.Id == paymentId), cancellationToken);

    public Task<Proforma?> FindByInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        db.Proformas.Include(p => p.Payments).Include(p => p.Credit).Include(p => p.Invoice!.CreditNotes).AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Invoice!.Id == invoiceId, cancellationToken);

    public async Task<IReadOnlyList<Proforma>> ListAsync(CancellationToken cancellationToken) =>
        await db.Proformas.AsNoTracking().Include(p => p.Payments).Include(p => p.Credit).Include(p => p.Invoice!.CreditNotes).AsSplitQuery()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<string?> FindReceiptByReferenceAsync(string reference, CancellationToken cancellationToken) =>
        db.Set<Payment>().AsNoTracking()
            .Where(p => p.Reference.ToLower() == reference.ToLower())
            .Select(p => p.Number)
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(BankAccount account) => db.BankAccounts.Add(account);

    public void Remove(BankAccount account) => db.BankAccounts.Remove(account);

    public Task<BankAccount?> FindBankAccountAsync(Guid id, CancellationToken cancellationToken) =>
        db.BankAccounts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<BankAccount>> ListBankAccountsAsync(CancellationToken cancellationToken) =>
        await db.BankAccounts.AsNoTracking().OrderBy(a => a.Currency).ThenBy(a => a.CreatedAt).ToListAsync(cancellationToken);
}

internal sealed class PrivacyRepository(ClientsDbContext db) : IPrivacyRepository
{
    private IQueryable<ConsentRecord> Consents => db.Consents.AsNoTracking().OrderByDescending(c => c.GrantedAt).ThenBy(c => c.Purpose);

    public void Add(DataRequest request) => db.DataRequests.Add(request);

    public void Add(ConsentLink link) => db.ConsentLinks.Add(link);

    public async Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(CancellationToken cancellationToken) => await Consents.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConsentRecord>> ListConsentsOfAsync(Guid companyId, string subjectName, CancellationToken cancellationToken) =>
        await Consents.Where(c => c.CompanyId == companyId && c.SubjectName.ToLower() == subjectName.Trim().ToLower()).ToListAsync(cancellationToken);

    public Task<ConsentRecord?> FindConsentAsync(Guid id, CancellationToken cancellationToken) => db.Consents.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DataRequest>> ListRequestsAsync(CancellationToken cancellationToken) =>
        await db.DataRequests.AsNoTracking().OrderByDescending(r => r.DueOn).ThenByDescending(r => r.Number).ToListAsync(cancellationToken);

    public Task<DataRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) => db.DataRequests.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<ConsentLink?> FindLinkAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.ConsentLinks.AsNoTracking().SingleOrDefaultAsync(l => l.TokenHash == tokenHash, cancellationToken);
}
