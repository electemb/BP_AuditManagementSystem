using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.Identity.Contracts;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;
using ICompanyDirectory = Crm.Clients.Contracts.ICompanyDirectory;

namespace Crm.Auditors.Application;

/// <summary>Finds auditors and turns them into what the API returns, the same way for every service.</summary>
public sealed class AuditorReader(
    IAuditorRepository auditors,
    IAuditFirmRepository firms,
    IConductRepository conduct,
    AuditorAccess access,
    ISchemeDirectory schemes,
    ICompanyDirectory companies)
{
    private const int PanLength = 10;

    public sealed record Names(
        IReadOnlyDictionary<string, string> Schemes, IReadOnlyDictionary<Guid, string> Firms, DateOnly Today, string ConductVersion);

    /// <summary>The auditor, for someone who may change the pool. An ended engagement cannot be changed.</summary>
    /// <param name="ownToo">The change is one an auditor may make to their own record.</param>
    public async Task<(Auditor? Auditor, Error? Error)> FindForUpdateAsync(Guid id, CancellationToken cancellationToken, bool ownToo = false)
    {
        var office = await access.MayUpdateAsync(cancellationToken);
        if (!office && !ownToo)
        {
            return (null, AuditorsErrors.NotAllowed);
        }

        var auditor = await auditors.FindAsync(id, cancellationToken);
        if (!office && (auditor is null || !await access.IsOwnAsync(auditor, Permissions.AuditorPool.Update, cancellationToken)))
        {
            return (null, AuditorsErrors.NotAllowed);
        }

        return auditor is null ? (null, AuditorsErrors.AuditorNotFound)
            : auditor.Status == AuditorStatus.Ended ? (null, AuditorsErrors.Ended)
            : (auditor, null);
    }

    /// <summary>The auditor, for someone who reads the pool, or for the auditor themselves. Null otherwise.</summary>
    public async Task<Auditor?> FindForReadAsync(Guid id, CancellationToken cancellationToken)
    {
        var auditor = await auditors.FindAsync(id, cancellationToken);
        return auditor is not null
            && (await access.MayReadAsync(cancellationToken) || await access.IsOwnAsync(auditor, Permissions.AuditorPool.Read, cancellationToken))
            ? auditor
            : null;
    }

    public async Task<Names> NamesAsync(CancellationToken cancellationToken) => new(
        (await schemes.ListAsync(cancellationToken)).ToDictionary(s => s.Code, s => s.Name, StringComparer.Ordinal),
        (await firms.ListAsync(cancellationToken)).ToDictionary(f => f.Id, f => f.Name),
        access.Today,
        (await conduct.CurrentAsync(cancellationToken)).Version);

    public static AuditorListItem ToListItem(Auditor auditor, Names names) => new(
        auditor.Id, auditor.FullName, auditor.Type.ToString(), auditor.Employment.ToString(), auditor.FirmId, FirmName(auditor, names),
        auditor.BaseCity, auditor.Languages, Qualifications(auditor, names), auditor.HasAccepted(names.ConductVersion), auditor.Status.ToString());

    public async Task<AuditorResponse> ToResponseAsync(Auditor auditor, CancellationToken cancellationToken)
    {
        var names = await NamesAsync(cancellationToken);
        var companyNames = await companies.GetNamesAsync([.. auditor.Conflicts.Select(c => c.CompanyId)], cancellationToken);
        var mayUpdate = await access.MayUpdateAsync(cancellationToken);
        var maySeeTerms = await access.MaySeeTermsAsync(cancellationToken);
        var maySeeBank = await access.MaySeeBankAsync(cancellationToken);

        // Auditors see their own contact details, fee and bank account. The account number stays masked.
        var own = await access.IsOwnAsync(auditor, Permissions.AuditorPool.Read, cancellationToken);
        var seesTerms = maySeeTerms || own;
        var seesBank = maySeeBank || own;
        var open = auditor.Status != AuditorStatus.Ended;
        return new AuditorResponse(
            auditor.Id, auditor.FullName, auditor.Type.ToString(), auditor.Employment.ToString(), auditor.FirmId, FirmName(auditor, names),
            auditor.ContractFrom, auditor.ContractTo, auditor.HasAccepted(names.ConductVersion) ? auditor.ConductAcceptedAt : null,
            auditor.BaseCity, auditor.Languages, auditor.Regions,
            own ? auditor.Phone : PersonalData.MaskPhone(auditor.Phone), own ? auditor.Email : PersonalData.MaskEmail(auditor.Email),
            auditor.Status.ToString(), auditor.JoinedOn, auditor.EndedOn, auditor.EndReason,
            auditor.IsExternal ? new OnboardingResponse(auditor.KycVerified, auditor.TermsSigned, auditor.NdaSigned, auditor.HasBank) : null,
            Qualifications(auditor, names),
            [
                .. auditor.Conflicts.OrderBy(c => c.DeclaredOn).Select(c => new ConflictResponse(
                    c.Id, c.CompanyId, companyNames.GetValueOrDefault(c.CompanyId, "A company that was removed"), c.Reason, c.DeclaredOn)),
            ],
            [
                .. auditor.Availability.OrderBy(p => p.From).Select(p => new AvailabilityResponse(p.Id, p.Kind.ToString(), p.Label, p.From, p.To)),
            ],
            [
                // Newest first within a kind, which puts the highest qualification at the top.
                .. auditor.Cv.OrderBy(e => e.Kind).ThenByDescending(e => e.Year ?? e.From?.Year ?? 0).ThenByDescending(e => e.From).Select(e => new CvResponse(
                    e.Id, e.Kind.ToString(), e.Title, e.Organisation, e.Level, e.Reference, e.Year, e.From, e.To, e.Hours, e.Notes, e.FileName)),
            ],
            [
                .. auditor.PastAudits.OrderByDescending(p => p.AuditedOn).Select(p => new PastAuditResponse(
                    p.Id, p.Client, p.SchemeCode, names.Schemes.GetValueOrDefault(p.SchemeCode, p.SchemeCode), p.AuditedOn, p.ManDays, p.Role,
                    p.ProofFileName)),
            ],
            seesTerms
                ? new TermsResponse(
                    auditor.FeeBasis.ToString(), auditor.Rate, Auditor.Currency, auditor.RateValidFrom, auditor.RateValidTo,
                    seesBank && auditor.PanTail is { } tail ? new string('X', PanLength - tail.Length) + tail : null,
                    auditor.ProtectedPan is not null,
                    auditor.IdFileName)
                : null,
            seesBank && auditor.HasBank
                ? new BankResponse(
                    auditor.BankName!, new string('X', Math.Max(0, auditor.AccountLength - auditor.AccountTail!.Length)) + auditor.AccountTail,
                    auditor.Ifsc ?? string.Empty)
                : null,
            seesBank,
            new AuditorRights(
                mayUpdate && open,
                mayUpdate,
                maySeeBank && auditor.ProtectedPan is not null,
                auditor.HasBank && await access.MayAsync(Permissions.AuditorPool.ReadBankDetails, cancellationToken),
                auditor.IdFileId is not null && await access.MayAsync(Permissions.AuditorPool.ReadKyc, cancellationToken),
                await access.MayAsync(Permissions.Scheduling.Read, cancellationToken)));
    }

    private static string? FirmName(Auditor auditor, Names names) =>
        auditor.FirmId is { } firmId ? names.Firms.GetValueOrDefault(firmId) : null;

    private static IReadOnlyList<QualificationResponse> Qualifications(Auditor auditor, Names names) =>
    [
        .. auditor.Qualifications.OrderBy(q => q.SchemeCode, StringComparer.Ordinal).ThenBy(q => q.ValidTo).Select(q => new QualificationResponse(
            q.Id, q.SchemeCode, names.Schemes.GetValueOrDefault(q.SchemeCode, q.SchemeCode), q.RegistrationNumber, q.ValidFrom, q.ValidTo,
            q.ProofFileName, q.StatusOn(names.Today).ToString())),
    ];
}
