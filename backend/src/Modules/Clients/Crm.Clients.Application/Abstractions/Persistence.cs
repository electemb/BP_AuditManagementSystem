using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Leads;
using Crm.Clients.Domain.Privacy;
using Crm.Clients.Domain.Research;

namespace Crm.Clients.Application.Abstractions;

/// <summary>Commits everything changed in the clients module during the current request.</summary>
public interface IClientsUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ILeadRepository
{
    void Add(Lead lead);

    void Remove(Lead lead);

    /// <summary>The lead with its activities, tracked.</summary>
    Task<Lead?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Lead>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>All leads without activities, read-only. Limited to one owner when <paramref name="ownerId"/> is given.</summary>
    Task<IReadOnlyList<Lead>> ListAsync(Guid? ownerId, CancellationToken cancellationToken);
}

public interface ICompanyRepository
{
    void Add(Company company);

    void Remove(Company company);

    /// <summary>The company with its contacts and KYC documents, tracked.</summary>
    Task<Company?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>All companies with their KYC documents, by trade name. Read-only.</summary>
    Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken);

    Task<Company?> FindByTaxIdAsync(string taxId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetTradeNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}

public interface IFacilityRepository
{
    void Add(Facility facility);

    void Remove(Facility facility);

    Task<Facility?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Facilities by name, read-only. Limited to one company when <paramref name="companyId"/> is given.</summary>
    Task<IReadOnlyList<Facility>> ListAsync(Guid? companyId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, int>> CountByCompanyAsync(CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>The facility that already holds this ID on the scheme's portal, if any.</summary>
    Task<Facility?> FindByPortalIdAsync(string schemeCode, string value, CancellationToken cancellationToken);
}

public interface IEnrollmentRepository
{
    void Add(Enrollment enrollment);

    void Remove(Enrollment enrollment);

    /// <summary>The enrollment with its status history, tracked.</summary>
    Task<Enrollment?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The enrollments with these ids, without their history. Read-only.</summary>
    Task<IReadOnlyList<Enrollment>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Newest first, read-only. Limited to one client when <paramref name="companyId"/> is given.</summary>
    Task<IReadOnlyList<Enrollment>> ListAsync(Guid? companyId, CancellationToken cancellationToken);

    /// <summary>Every approved enrollment, newest first. Read-only.</summary>
    Task<IReadOnlyList<Enrollment>> ListApprovedAsync(CancellationToken cancellationToken);

    /// <summary>An enrollment for this facility and scheme that has not been decided yet, if any.</summary>
    Task<Enrollment?> FindOpenAsync(Guid facilityId, string schemeCode, CancellationToken cancellationToken);

    Task<int> CountForFacilityAsync(Guid facilityId, CancellationToken cancellationToken);

    /// <summary>Enrollments that this company pays for or is the client of.</summary>
    Task<int> CountForCompanyAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>The next number of the year, such as ENR-2027-0031. Numbers are never reused.</summary>
    Task<string> NextNumberAsync(int year, CancellationToken cancellationToken);

    void AddConsent(ConsentRecord consent);

    /// <summary>Newest first, read-only.</summary>
    Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(Guid companyId, CancellationToken cancellationToken);

    void AddLink(EnrollmentLink link);

    Task<EnrollmentLink?> FindLinkAsync(string tokenHash, CancellationToken cancellationToken);
}

/// <summary>Consents across all clients, and the requests people make about their own data.</summary>
public interface IPrivacyRepository
{
    void Add(DataRequest request);

    void Add(ConsentLink link);

    /// <summary>Every consent, newest first. Read-only.</summary>
    Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(CancellationToken cancellationToken);

    /// <summary>What one person agreed to for one company, newest first. Read-only.</summary>
    Task<IReadOnlyList<ConsentRecord>> ListConsentsOfAsync(Guid companyId, string subjectName, CancellationToken cancellationToken);

    Task<ConsentRecord?> FindConsentAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every request, latest due first. Read-only.</summary>
    Task<IReadOnlyList<DataRequest>> ListRequestsAsync(CancellationToken cancellationToken);

    Task<DataRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken);

    Task<ConsentLink?> FindLinkAsync(string tokenHash, CancellationToken cancellationToken);
}

public interface IResearchRepository
{
    void Add(ResearchFile file);

    /// <summary>The research file with its checks, tracked.</summary>
    Task<ResearchFile?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The research on one enrollment with its checks, if it has started. Read-only.</summary>
    Task<ResearchFile?> FindByEnrollmentAsync(Guid enrollmentId, CancellationToken cancellationToken);

    /// <summary>Every research file with its checks, newest first. Read-only.</summary>
    Task<IReadOnlyList<ResearchFile>> ListAsync(CancellationToken cancellationToken);
}

public interface ICommercialRepository
{
    /// <summary>The organisation's business details, tracked, or null until they have been saved once.</summary>
    Task<BusinessProfile?> FindProfileAsync(CancellationToken cancellationToken);

    void Add(BusinessProfile profile);

    void Add(RateCard card);

    void Remove(RateCard card);

    /// <summary>The rate card with its size bands, tracked.</summary>
    Task<RateCard?> FindRateCardAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every rate card with its size bands, by scheme and region. Read-only.</summary>
    Task<IReadOnlyList<RateCard>> ListRateCardsAsync(CancellationToken cancellationToken);

    /// <summary>The next number of a document series in a financial year. Numbers are never reused.</summary>
    Task<int> NextNumberAsync(string series, string financialYear, CancellationToken cancellationToken);
}

public interface IQuotationRepository
{
    void Add(Quotation quotation);

    void Remove(Quotation quotation);

    /// <summary>The quotation with its fees and revisions, tracked.</summary>
    Task<Quotation?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Quotations with their fees, newest first, read-only. Limited to one owner when <paramref name="ownerId"/> is given.</summary>
    Task<IReadOnlyList<Quotation>> ListAsync(Guid? ownerId, CancellationToken cancellationToken);

    /// <summary>The quotations with these ids, with their fees. Read-only.</summary>
    Task<IReadOnlyList<Quotation>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>The newest quotation of each of these enrollments that has not been rejected. Read-only.</summary>
    Task<IReadOnlyDictionary<Guid, Quotation>> LiveByEnrollmentAsync(IReadOnlyCollection<Guid>? enrollmentIds, CancellationToken cancellationToken);
}

public interface IAgreementRepository
{
    void Add(Agreement agreement);

    Task<Agreement?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The quotation's agreement that is signed or still waiting for the client, tracked.</summary>
    Task<Agreement?> FindCurrentAsync(Guid quotationId, CancellationToken cancellationToken);

    Task<Agreement?> FindByLinkAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Newest first, read-only.</summary>
    Task<IReadOnlyList<Agreement>> ListAsync(CancellationToken cancellationToken);
}

public interface IBillingRepository
{
    void Add(Proforma proforma);

    /// <summary>The proforma with its receipts and credit exception, tracked.</summary>
    Task<Proforma?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The proforma raised from this agreement, if any. Read-only.</summary>
    Task<Proforma?> FindByAgreementAsync(Guid agreementId, CancellationToken cancellationToken);

    /// <summary>The proforma a receipt belongs to, with all its receipts. Read-only.</summary>
    Task<Proforma?> FindByPaymentAsync(Guid paymentId, CancellationToken cancellationToken);

    /// <summary>The proforma a tax invoice belongs to, with its receipts, invoice and credit notes, tracked.</summary>
    Task<Proforma?> FindByInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken);

    /// <summary>Every proforma with its receipts and credit exception, newest first. Read-only.</summary>
    Task<IReadOnlyList<Proforma>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The number of the receipt that already carries this bank reference, if any.</summary>
    Task<string?> FindReceiptByReferenceAsync(string reference, CancellationToken cancellationToken);

    void Add(BankAccount account);

    void Remove(BankAccount account);

    Task<BankAccount?> FindBankAccountAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Rupee accounts first, then in the order they were added. Read-only.</summary>
    Task<IReadOnlyList<BankAccount>> ListBankAccountsAsync(CancellationToken cancellationToken);
}
