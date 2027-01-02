using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Privacy;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application.Privacy;

/// <summary>
/// The register of consents and the requests people make about their own data (SRS FR-ENR-05, NFR-PII-01 to 04).
/// For Admin only, apart from what a person does through their own link.
/// </summary>
public sealed class PrivacyService(
    IPrivacyRepository privacy,
    ICompanyRepository companies,
    ILeadRepository leads,
    ICommercialRepository commercial,
    IClientsUnitOfWork unitOfWork,
    IUserLookup users,
    ClientAccess access,
    IAuditTrail audit)
{
    private const string Series = "DR";

    /// <summary>Requests are numbered in one series that does not start again each year.</summary>
    private const string NoYear = "all";
    private const string RequestType = "Data request";
    private const string ConsentType = "Consent";

    public async Task<Result<IReadOnlyList<ConsentRegisterLine>>> ListConsentsAsync(CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        var names = (await companies.ListAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.TradeName);
        return Result<IReadOnlyList<ConsentRegisterLine>>.Success(
            [.. (await privacy.ListConsentsAsync(cancellationToken)).Select(c => ToLine(c, names))]);
    }

    /// <summary>Records that a person took back one consent. The others stay as they are.</summary>
    public async Task<Result<ConsentRegisterLine>> WithdrawAsync(Guid id, string note, CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        if (await privacy.FindConsentAsync(id, cancellationToken) is not { } consent)
        {
            return ClientsErrors.ConsentNotFound;
        }

        if (!consent.Withdraw(note, access.UserId, access.Now))
        {
            return ClientsErrors.ConsentWithdrawn;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", ConsentType, consent.SubjectName, consent.Id, $"Consent withdrawn: {PurposeText(consent.Purpose)}.", note.Trim()), cancellationToken);
        var company = await companies.FindAsync(consent.CompanyId, cancellationToken);
        return ToLine(consent, new Dictionary<Guid, string> { [consent.CompanyId] = company!.TradeName });
    }

    /// <summary>A link for the person who gave this consent. It shows everything they agreed to for the company.</summary>
    public async Task<Result<ConsentLinkResponse>> CreateLinkAsync(Guid consentId, CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        if (await privacy.FindConsentAsync(consentId, cancellationToken) is not { } consent)
        {
            return ClientsErrors.ConsentNotFound;
        }

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var link = new ConsentLink(Hash(token), consent.CompanyId, consent.SubjectName, access.UserId, access.Now);
        privacy.Add(link);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Create", ConsentType, consent.SubjectName, consent.Id, $"Consent link created. It expires in {ConsentLink.LifetimeInDays} days."), cancellationToken);
        return new ConsentLinkResponse(token, link.SubjectName, link.ExpiresAt);
    }

    public async Task<Result<DataRequestListResponse>> ListRequestsAsync(CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        return new DataRequestListResponse(
            await ToLinesAsync(await privacy.ListRequestsAsync(cancellationToken), cancellationToken),
            [.. (await companies.ListAsync(cancellationToken)).Select(c => new CompanyOption(c.Id, c.TradeName, c.Relationship.ToString()))],
            access.Today);
    }

    public async Task<Result<DataRequestLine>> RecordAsync(DataRequestRequest request, CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        if (request.ReceivedOn > access.Today)
        {
            return ClientsErrors.Field("data_requests.future", nameof(request.ReceivedOn), "Choose today or an earlier date.");
        }

        if (await companies.FindAsync(request.CompanyId!.Value, cancellationToken) is not { } company)
        {
            return ClientsErrors.Field("data_requests.company_unknown", nameof(request.CompanyId), "Choose the company.");
        }

        var received = await ReceiveAsync(
            Enum.Parse<DataRequestType>(request.Type!), request.PersonName!, company.Id, request.ReceivedOn!.Value, request.IdentityChecked, request.Details!, access.UserId, cancellationToken);
        return (await ToLinesAsync([received], cancellationToken))[0];
    }

    public async Task<Result<DataRequestLine>> CompleteAsync(Guid id, CompleteDataRequestRequest request, CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        if (await privacy.FindRequestAsync(id, cancellationToken) is not { } found)
        {
            return ClientsErrors.DataRequestNotFound;
        }

        if (request.IdentityChecked && !found.IdentityChecked)
        {
            found.ConfirmIdentity();
        }

        if (!found.IdentityChecked)
        {
            return ClientsErrors.Field("data_requests.identity", nameof(request.IdentityChecked), "Check who is asking before you complete the request.");
        }

        if (!found.Complete(request.Outcome!, access.UserId, access.Today))
        {
            return ClientsErrors.DataRequestCompleted;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", RequestType, found.Number, found.Id, "Data request completed.", request.Outcome!.Trim() is { Length: > 500 } text ? text[..500] : request.Outcome.Trim()), cancellationToken);
        return (await ToLinesAsync([found], cancellationToken))[0];
    }

    /// <summary>Everything held about the person at the company, in full, for the copy they asked for. Each export is logged.</summary>
    public async Task<Result<PersonalDataExport>> ExportAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await MayAsync(cancellationToken))
        {
            return ClientsErrors.PrivacyNotAllowed;
        }

        if (await privacy.FindRequestAsync(id, cancellationToken) is not { } found)
        {
            return ClientsErrors.DataRequestNotFound;
        }

        if (found.Type != DataRequestType.Access)
        {
            return ClientsErrors.NotAnAccessRequest;
        }

        if (!found.IdentityChecked)
        {
            return ClientsErrors.IdentityNotChecked;
        }

        var items = new List<PersonalDataItem>();
        void Add(string record, string field, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                items.Add(new PersonalDataItem(record, field, value));
            }
        }

        var company = await companies.FindAsync(found.CompanyId, cancellationToken);
        foreach (var contact in company?.Contacts.Where(c => Same(c.FullName, found.PersonName)) ?? [])
        {
            Add("Contact", "Company", company!.TradeName);
            Add("Contact", "Name", contact.FullName);
            Add("Contact", "Role", contact.Role);
            Add("Contact", "Mobile", contact.Phone);
            Add("Contact", "Email", contact.Email);
            Add("Contact", "Consent recorded", Moment(contact.ConsentAt));
        }

        // A lead is kept apart from the company it became, so its name is matched too.
        foreach (var lead in (await leads.ListAsync(null, cancellationToken)).Where(l =>
                     l.ContactName is not null && Same(l.ContactName, found.PersonName)
                     && company is not null && (Same(l.BusinessName, company.TradeName) || Same(l.BusinessName, company.LegalName))))
        {
            Add("Lead", "Business", lead.BusinessName);
            Add("Lead", "Name", lead.ContactName);
            Add("Lead", "Job title", lead.JobTitle);
            Add("Lead", "Mobile", lead.Phone);
            Add("Lead", "Email", lead.Email);
            Add("Lead", "Consent recorded", Moment(lead.ConsentAt));
        }

        foreach (var consent in await privacy.ListConsentsOfAsync(found.CompanyId, found.PersonName, cancellationToken))
        {
            var state = consent.WithdrawnAt is { } withdrawn ? $", withdrawn {Moment(withdrawn)}" : string.Empty;
            Add("Consent", PurposeText(consent.Purpose), $"Given {Moment(consent.GrantedAt)}, {consent.Channel}, privacy notice {consent.NoticeVersion}{state}");
            Add("Consent", "IP address", consent.IpAddress);
            Add("Consent", "Browser", consent.UserAgent);
        }

        foreach (var request in (await privacy.ListRequestsAsync(cancellationToken)).Where(r => r.CompanyId == found.CompanyId && Same(r.PersonName, found.PersonName)))
        {
            Add("Data request", request.Number, $"{request.Type}, received {request.ReceivedOn:dd MMM yyyy}: {request.Details}");
        }

        await audit.WriteAsync(new AuditRecord("Export", RequestType, found.Number, found.Id, "Personal data exported for the person."), cancellationToken);
        return new PersonalDataExport(found.Number, found.PersonName, items);
    }

    public async Task<Result<ClientConsentPage>> OpenLinkAsync(string token, CancellationToken cancellationToken)
    {
        var (link, error) = await FindLinkAsync(token, cancellationToken);
        return link is null ? error! : await ToPageAsync(link, cancellationToken);
    }

    public async Task<Result<ClientConsentPage>> WithdrawByLinkAsync(string token, Guid consentId, CancellationToken cancellationToken)
    {
        var (link, error) = await FindLinkAsync(token, cancellationToken);
        if (link is null)
        {
            return error!;
        }

        if (await privacy.FindConsentAsync(consentId, cancellationToken) is not { } consent
            || consent.CompanyId != link.CompanyId || !Same(consent.SubjectName, link.SubjectName))
        {
            return ClientsErrors.ConsentNotFound;
        }

        if (consent.Withdraw("Withdrawn by the person, through their link", null, access.Now))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                new AuditRecord("Update", ConsentType, consent.SubjectName, consent.Id, $"Consent withdrawn: {PurposeText(consent.Purpose)}.", consent.WithdrawalNote), cancellationToken);
        }

        return await ToPageAsync(link, cancellationToken);
    }

    public async Task<Result<ClientDataRequestReceipt>> RequestByLinkAsync(string token, ClientDataRequest request, CancellationToken cancellationToken)
    {
        var (link, error) = await FindLinkAsync(token, cancellationToken);
        if (link is null)
        {
            return error!;
        }

        // A second press of the button must not make a second request.
        var type = Enum.Parse<DataRequestType>(request.Type!);
        var open = (await privacy.ListRequestsAsync(cancellationToken)).FirstOrDefault(r =>
            r.CompletedOn is null && r.Type == type && r.CompanyId == link.CompanyId && Same(r.PersonName, link.SubjectName));
        var received = open ?? await ReceiveAsync(type, link.SubjectName, link.CompanyId, access.Today, false, request.Details!, null, cancellationToken);
        return new ClientDataRequestReceipt(received.Number, received.DueOn);
    }

    internal static string PurposeText(ConsentPurpose purpose) => purpose switch
    {
        ConsentPurpose.AuditServices => "Audit services",
        ConsentPurpose.ShareReportWithBrand => "Share report with brand",
        _ => "Marketing",
    };

    private static bool Same(string left, string right) => string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Moment(DateTimeOffset at) =>
        at.ToOffset(new TimeSpan(5, 30, 0)).ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture);

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private async ValueTask<bool> MayAsync(CancellationToken cancellationToken) =>
        await access.ScopeAsync(Permissions.Administration.ManageDataRequests, cancellationToken) == PermissionScope.All;

    private async Task<DataRequest> ReceiveAsync(
        DataRequestType type, string person, Guid companyId, DateOnly receivedOn, bool identityChecked, string details, Guid? by, CancellationToken cancellationToken)
    {
        var request = DataRequest.Receive(
            DataRequest.NumberFor(await commercial.NextNumberAsync(Series, NoYear, cancellationToken)), type, person, companyId, receivedOn, identityChecked, details, by, access.Now);
        privacy.Add(request);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Create", RequestType, request.Number, request.Id, $"{type} request {(by is null ? "made by the person" : "recorded")}, due {request.DueOn:dd MMM yyyy}."), cancellationToken);
        return request;
    }

    private async Task<(ConsentLink? Link, Error? Error)> FindLinkAsync(string token, CancellationToken cancellationToken)
    {
        var link = token.Length > 200 ? null : await privacy.FindLinkAsync(Hash(token), cancellationToken);
        return link is null ? (null, ClientsErrors.ConsentLinkNotFound)
            : link.ExpiresAt <= access.Now ? (null, ClientsErrors.ConsentLinkExpired)
            : (link, null);
    }

    private async Task<ClientConsentPage> ToPageAsync(ConsentLink link, CancellationToken cancellationToken) => new(
        link.SubjectName,
        (await companies.FindAsync(link.CompanyId, cancellationToken))?.TradeName ?? string.Empty,
        [.. (await privacy.ListConsentsOfAsync(link.CompanyId, link.SubjectName, cancellationToken)).Select(CompanyService.ToResponse)]);

    private async Task<IReadOnlyList<DataRequestLine>> ToLinesAsync(IReadOnlyList<DataRequest> requests, CancellationToken cancellationToken)
    {
        var names = (await companies.ListAsync(cancellationToken)).ToDictionary(c => c.Id, c => c.TradeName);
        var people = await users.GetNamesAsync([.. requests.Where(r => r.CompletedBy is not null).Select(r => r.CompletedBy!.Value).Distinct()], cancellationToken);
        return
        [
            .. requests.Select(r => new DataRequestLine(
                r.Id, r.Number, r.Type.ToString(), r.PersonName, r.CompanyId, names.GetValueOrDefault(r.CompanyId, "Company removed"), r.ReceivedOn, r.DueOn,
                r.IdentityChecked, r.Details, r.CompletedOn is null ? "InProgress" : "Completed", r.CompletedOn, r.Outcome,
                r.CompletedBy is { } by ? people.GetValueOrDefault(by) : null, r.RecordedBy is null)),
        ];
    }

    private static ConsentRegisterLine ToLine(ConsentRecord c, IReadOnlyDictionary<Guid, string> names) => new(
        c.Id, c.SubjectName, c.CompanyId, names.GetValueOrDefault(c.CompanyId, "Company removed"), c.Purpose.ToString(), c.NoticeVersion, c.Channel,
        c.IpAddress, c.GrantedAt, c.WithdrawnAt, c.WithdrawalNote);
}
