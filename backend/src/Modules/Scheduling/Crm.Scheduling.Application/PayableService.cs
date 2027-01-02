using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>
/// What auditors are owed after fieldwork. Operations approves it, Finance pays it at the bank and
/// records the payment here (SRS FR-PAY-01 to 05).
/// </summary>
public sealed class PayableService(
    PayableIntake intake,
    IPayableRepository payables,
    IAuditRepository audits,
    IExpenseRepository expenses,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    SchedulingAccess access,
    IAuditorRoster roster,
    ISchedulingFeed feed,
    IAuditTrail audit)
{
    private const string EntityType = "Payable";

    public async Task<Result<PayableListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Payables.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        return new PayableListResponse(
            await ToLinesAsync(await payables.ListAsync(cancellationToken), cancellationToken), await RightsAsync(cancellationToken));
    }

    /// <summary>The signed-in auditor's own fees. An employee is paid a salary and only claims expenses.</summary>
    public async Task<Result<IReadOnlyList<PayableLine>>> MineAsync(CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { External: true } me)
        {
            return SchedulingErrors.NotAnExternalAuditor;
        }

        await intake.RefreshAsync(cancellationToken);
        return Result<IReadOnlyList<PayableLine>>.Success(await ToLinesAsync(await payables.ListForAuditorAsync(me.Id, cancellationToken), cancellationToken));
    }

    public async Task<Result<PayableDetail>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Payables.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        return await payables.FindAsync(id, cancellationToken) is { } payable
            ? await ToDetailAsync(payable, cancellationToken)
            : SchedulingErrors.PayableNotFound;
    }

    public async Task<Result<PayableDetail>> ApproveAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Payables.Approve, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        if (await payables.FindAsync(id, cancellationToken) is not { } payable)
        {
            return SchedulingErrors.PayableNotFound;
        }

        var claims = await ClaimsAsync(payable, cancellationToken);
        if (payable.Status == PayableStatus.Raised && Waiting(claims) > 0)
        {
            return SchedulingErrors.ClaimsWaiting;
        }

        if (!payable.Approve(Approved(claims), access.UserId, access.Today, access.Now))
        {
            return SchedulingErrors.PayableDecided;
        }

        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.PayableChanged;
        }

        await LogApprovalAsync(payable, cancellationToken);
        return await ToDetailAsync(payable, cancellationToken);
    }

    /// <summary>Approves every given payable that can be. The rest are left as they are.</summary>
    public async Task<Result<PayablesApprovedResponse>> ApproveManyAsync(PayableIdsRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Payables.Approve, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var approved = new List<Payable>();
        var waiting = 0;
        foreach (var payable in (await payables.FindManyAsync([.. request.Ids!.Distinct()], cancellationToken)).Where(p => p.Status == PayableStatus.Raised))
        {
            var claims = await ClaimsAsync(payable, cancellationToken);
            if (Waiting(claims) > 0)
            {
                waiting++;
            }
            else if (payable.Approve(Approved(claims), access.UserId, access.Today, access.Now))
            {
                approved.Add(payable);
            }
        }

        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.PayableChanged;
        }

        foreach (var payable in approved)
        {
            await LogApprovalAsync(payable, cancellationToken);
        }

        return new PayablesApprovedResponse(approved.Count, waiting);
    }

    /// <summary>Records a payment that was made at the bank.</summary>
    public async Task<Result<PayableDetail>> PayAsync(Guid id, RecordPayoutRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Payables.Update, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        if (await payables.FindAsync(id, cancellationToken) is not { } payable)
        {
            return SchedulingErrors.PayableNotFound;
        }

        var tax = request.TaxDeducted ?? 0m;
        if (tax > payable.Fee)
        {
            return SchedulingErrors.Field("payables.tax_too_high", "taxDeducted", "The tax cannot be more than the fee.");
        }

        var paidOn = request.PaidOn!.Value;
        if (paidOn > access.Today || paidOn < payable.RaisedOn)
        {
            return SchedulingErrors.Field("payables.paid_on", "paidOn", $"Choose a date from {payable.RaisedOn:dd MMM yyyy} to today.");
        }

        if (!payable.Pay(new Payout(tax, paidOn, Enum.Parse<PayoutMode>(request.Mode!), request.Reference!.Trim()), access.UserId))
        {
            return SchedulingErrors.PayableNotApproved;
        }

        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.PayableChanged;
        }

        await audit.WriteAsync(
            new AuditRecord(
                "Update", EntityType, payable.Number, payable.Id,
                $"Payment of {Payable.Currency} {payable.Fee + payable.Expenses - tax:0.00} recorded, {tax:0.00} tax deducted."),
            cancellationToken);
        return await ToDetailAsync(payable, cancellationToken);
    }

    /// <summary>What each audit earned and cost, for everyone but Operations.</summary>
    public async Task<Result<MarginResponse>> MarginAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Billing.ReadMargin, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        await intake.RefreshAsync(cancellationToken);
        var lines = await ToLinesAsync(await payables.ListAsync(cancellationToken), cancellationToken);
        var found = (await audits.FindManyAsync([.. lines.Select(l => l.AuditId)], cancellationToken)).ToDictionary(a => a.Id);
        var fees = await feed.GetFeesAsync([.. found.Values.Select(a => a.QuotationId).Distinct()], cancellationToken);
        return new MarginResponse(
        [
            .. lines.Where(l => fees.ContainsKey(found[l.AuditId].QuotationId)).Select(l =>
            {
                var fee = fees[found[l.AuditId].QuotationId];
                decimal? margin = fee.Currency == Payable.Currency ? fee.Net - l.Fee - l.Expenses : null;
                return new MarginLine(
                    l.AuditId, l.AuditNumber, l.CompanyName, l.Scheme, l.AuditorName, l.External, fee.Currency, fee.Net, l.Fee, l.Expenses,
                    margin, fee.Net > 0 ? margin / fee.Net * 100m : null);
            }),
        ]);
    }

    private static int Waiting(IEnumerable<Expense> claims) => claims.Count(e => e.Status == ExpenseStatus.Submitted);

    private static decimal Approved(IEnumerable<Expense> claims) => claims.Where(e => e.Status == ExpenseStatus.Approved).Sum(e => e.Amount);

    private async Task LogApprovalAsync(Payable payable, CancellationToken cancellationToken) =>
        await audit.WriteAsync(
            new AuditRecord(
                "Approve", EntityType, payable.Number, payable.Id,
                payable.Status == PayableStatus.Paid ? "Payable approved. Nothing was owed." : $"Payable of {Payable.Currency} {payable.Fee + payable.Expenses:0.00} approved."),
            cancellationToken);

    /// <summary>An auditor who was replaced before the visit has no claims on the audit, but the filter costs nothing.</summary>
    private async Task<List<Expense>> ClaimsAsync(Payable payable, CancellationToken cancellationToken) =>
        [.. (await expenses.ListForAuditAsync(payable.AuditId, cancellationToken)).Where(e => e.AuditorId == payable.AuditorId)];

    private async Task<PayableRights> RightsAsync(CancellationToken cancellationToken) => new(
        await access.MayAsync(Permissions.Payables.Approve, cancellationToken),
        await access.MayAsync(Permissions.Payables.Update, cancellationToken),
        await access.MayAsync(Permissions.Billing.ReadMargin, cancellationToken));

    private async Task<PayableDetail> ToDetailAsync(Payable payable, CancellationToken cancellationToken)
    {
        var claims = await ClaimsAsync(payable, cancellationToken);
        var found = (await audits.FindManyAsync([payable.AuditId], cancellationToken))[0];
        var names = await reader.NamesAsync([found], [payable.AuditorId], cancellationToken);
        var auditor = await roster.FindAsync(payable.AuditorId, cancellationToken);
        return new PayableDetail(
            ToLine(payable, found, names, claims),
            found.ManDays,
            auditor is { External: true } ? auditor.Rate : null,
            auditor?.PerAudit ?? false,
            payable.Mode?.ToString(),
            [.. claims.OrderBy(e => e.SpentOn).Select(e => VisitReader.ToLine(e, found, names))],
            payable.SuggestedTax,
            access.Today,
            await RightsAsync(cancellationToken));
    }

    private async Task<IReadOnlyList<PayableLine>> ToLinesAsync(IReadOnlyList<Payable> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var found = (await audits.FindManyAsync([.. items.Select(p => p.AuditId)], cancellationToken)).ToDictionary(a => a.Id);
        var names = await reader.NamesAsync([.. found.Values], [.. items.Select(p => p.AuditorId)], cancellationToken);
        var claims = (await expenses.ListAsync(cancellationToken)).ToLookup(e => (e.AuditId, e.AuditorId));
        return [.. items.Select(p => ToLine(p, found[p.AuditId], names, claims[(p.AuditId, p.AuditorId)]))];
    }

    private static PayableLine ToLine(Payable payable, Audit found, AuditNames names, IEnumerable<Expense> claims)
    {
        var (name, external, _) = names.Auditor(payable.AuditorId);
        var raised = payable.Status == PayableStatus.Raised;
        var spent = raised ? Approved(claims) : payable.Expenses;
        return new PayableLine(
            payable.Id, payable.Number, found.Id, found.Number, names.Facility(found), names.Company(found), names.Scheme(found),
            payable.AuditorId, name, external, payable.RaisedOn, payable.Fee, spent, payable.TaxDeducted, payable.Fee + spent - payable.TaxDeducted,
            Payable.Currency, raised ? Waiting(claims) : 0, payable.Status.ToString(), payable.PaidOn, payable.Reference);
    }
}
