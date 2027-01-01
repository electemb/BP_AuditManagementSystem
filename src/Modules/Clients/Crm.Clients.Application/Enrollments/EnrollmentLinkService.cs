using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Leads;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Enrollments;

/// <summary>
/// Links that let a client with no account send their own enrollment (SRS FR-ENR-01).
/// A link works once and stops working on its expiry date.
/// </summary>
public sealed class EnrollmentLinkService(
    IEnrollmentRepository enrollments,
    ICompanyRepository companies,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    ISchemeDirectory schemes,
    EnrollmentApplicationService applications,
    IAuditTrail audit)
{
    public async Task<Result<EnrollmentLinkResponse>> CreateAsync(CreateEnrollmentLinkRequest request, CancellationToken cancellationToken)
    {
        var scheme = (await LiveSchemesAsync(cancellationToken))
            .FirstOrDefault(s => string.Equals(s.Code, request.SchemeCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (scheme is null)
        {
            return ClientsErrors.Field("enrollments.scheme_unknown", nameof(request.SchemeCode), "Choose a scheme.");
        }

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var link = new EnrollmentLink(
            Hash(token), request.ContactName, request.Email, scheme.Code, request.ExpiresInDays, access.UserId, access.Now);
        enrollments.AddLink(link);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Create", "Enrollment link", link.ContactName, link.Id, $"Enrollment link created. It expires in {request.ExpiresInDays} days."),
            cancellationToken);
        return new EnrollmentLinkResponse(link.Id, token, link.ContactName, link.ExpiresAt);
    }

    public async Task<Result<ClientEnrollmentFormResponse>> GetFormAsync(string token, CancellationToken cancellationToken)
    {
        var (link, error) = await FindOpenAsync(token, cancellationToken);
        if (link is null)
        {
            return error!;
        }

        return new ClientEnrollmentFormResponse(
            link.ContactName,
            link.Email,
            link.SchemeCode,
            [.. (await LiveSchemesAsync(cancellationToken)).Select(s => new SchemeOption(s.Code, s.Name, s.PortalName, s.FacilityIdLabel, s.IsLive))],
            ClientLists.Countries,
            ClientLists.IndianStates,
            ClientLists.KycDocumentTypes,
            ClientLists.FacilityTypes,
            ClientLists.Processes,
            Lead.PrivacyNoticeVersion);
    }

    public async Task<Result<ClientApplicationReceipt>> SubmitAsync(
        string token,
        ClientApplicationRequest request,
        IReadOnlyDictionary<string, KycUploadFile> uploads,
        ConsentOrigin origin,
        CancellationToken cancellationToken)
    {
        var (link, error) = await FindOpenAsync(token, cancellationToken);
        if (link is null)
        {
            return error!;
        }

        if (ClientLists.EuCountries.Contains(request.Country ?? string.Empty))
        {
            return ClientsErrors.Field(
                "enrollment_links.country_not_served", "Company.Country",
                "We cannot take applications from this country through this form yet. Please contact us.");
        }

        if (request.ReportNeededBy is { } neededBy && neededBy < access.Today)
        {
            return ClientsErrors.Field("enrollment_links.needed_by_in_past", nameof(request.ReportNeededBy), "Choose today or a later date.");
        }

        // A company we already know gets a new facility; it is not entered twice (SRS FR-ENR-06).
        var known = string.IsNullOrWhiteSpace(request.TaxId)
            ? null
            : await companies.FindByTaxIdAsync(request.TaxId.Trim().ToUpperInvariant(), cancellationToken);
        if (known is { Relationship: CompanyRelationship.Brand })
        {
            return ClientsErrors.Field("enrollment_links.tax_id_is_brand", "Company.TaxId", "We cannot use this tax ID here. Please contact us.");
        }

        var application = new EnrollmentApplicationRequest(
            LeadId: null,
            CompanyId: known?.Id,
            Company: known is not null
                ? null
                : new CompanyRequest(
                    request.LegalName ?? string.Empty, string.IsNullOrWhiteSpace(request.TradeName) ? request.LegalName : request.TradeName,
                    nameof(CompanyRelationship.Factory), request.Country ?? string.Empty,
                    request.State, null, request.TaxId, null, null, nameof(CompanyStatus.Active), nameof(DataRegion.India), false),
            FacilityId: null,
            Facility: request.Facility is null ? null : request.Facility with { PortalIds = [], Blackouts = [] },
            Consent: new ConsentInput(
                request.FullName ?? string.Empty, ClientLists.ClientLinkChannel, request.ConsentAuditServices,
                request.ConsentShareReport, request.ConsentMarketing),
            Contacts: [new ContactRequest(request.FullName ?? string.Empty, request.JobTitle, request.Phone ?? string.Empty, request.Email, true)],
            PayingCompanyId: null,
            Documents: request.Documents,
            SchemeCode: request.SchemeCode,
            PreferredFrom: null,
            PreferredTo: null,
            LastAuditOn: null,
            ScopeNotes: request.Notes);
        if (application.Facility is null)
        {
            return ClientsErrors.Field("enrollment_links.facility_required", "Facility.Name", "Enter the facility name.");
        }

        var actor = new ApplicationActor(
            null, link.CreatedBy, EnrollmentSource.ClientLink, origin, request.BuyerName, request.ReportNeededBy);
        var created = await applications.SubmitAsync(
            application, uploads, actor, enrollment => link.MarkUsed(enrollment.Id, access.Now), cancellationToken);
        return created.IsFailure ? created.Error! : new ClientApplicationReceipt(created.Value.Number);
    }

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private async Task<IReadOnlyList<SchemeSummary>> LiveSchemesAsync(CancellationToken cancellationToken) =>
        [.. (await schemes.ListAsync(cancellationToken)).Where(s => s.IsLive)];

    private async Task<(EnrollmentLink? Link, Error? Error)> FindOpenAsync(string token, CancellationToken cancellationToken)
    {
        var link = string.IsNullOrWhiteSpace(token) || token.Length > 100
            ? null
            : await enrollments.FindLinkAsync(Hash(token), cancellationToken);
        return link?.StateAt(access.Now) switch
        {
            null => (null, ClientsErrors.LinkNotFound),
            EnrollmentLinkState.Used => (null, ClientsErrors.LinkUsed),
            EnrollmentLinkState.Expired => (null, ClientsErrors.LinkExpired),
            _ => (link, null),
        };
    }
}
