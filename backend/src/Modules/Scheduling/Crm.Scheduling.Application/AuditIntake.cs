using Crm.Clients.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Domain;

namespace Crm.Scheduling.Application;

/// <summary>
/// Brings the scheduling records up to date before they are read: an audit is opened for each
/// engagement that has been paid for, and offers that were not answered in time are closed.
/// It is safe to run on every read, and by two people at once.
/// </summary>
public sealed class AuditIntake(
    ISchedulingFeed feed,
    IAuditRepository audits,
    IOfferRepository offers,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingAccess access)
{
    public const string AuditSeries = "AUD";
    public const string OfferSeries = "OF";

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await OpenAuditsAsync(cancellationToken);
        await ExpireOffersAsync(cancellationToken);
    }

    private async Task OpenAuditsAsync(CancellationToken cancellationToken)
    {
        var known = await audits.ListProformaIdsAsync(cancellationToken);
        var fresh = (await feed.ListClearedAsync(cancellationToken)).Where(e => !known.Contains(e.ProformaId)).ToList();
        if (fresh.Count == 0)
        {
            return;
        }

        var year = access.Today.Year;
        foreach (var engagement in fresh)
        {
            var number = Audit.NumberFor(year, await audits.NextNumberAsync(AuditSeries, year, cancellationToken));
            audits.Add(Audit.Create(
                number,
                new AuditSubject(
                    engagement.ProformaId, engagement.AgreementId, engagement.QuotationId, engagement.EnrollmentId, engagement.CompanyId,
                    engagement.PayingCompanyId, engagement.FacilityId, engagement.SchemeCode, engagement.ManDays),
                access.Now));
        }

        // Someone else opening the same audits a moment earlier is fine: theirs are kept.
        await unitOfWork.TrySaveNewAsync(cancellationToken);
    }

    private async Task ExpireOffersAsync(CancellationToken cancellationToken)
    {
        var now = access.Now;
        var expired = false;
        foreach (var offer in await offers.ListOpenAsync(cancellationToken))
        {
            expired |= offer.ExpireIfDue(now);
        }

        if (expired)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
