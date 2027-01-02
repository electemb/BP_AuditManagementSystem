using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using FluentValidation;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.Scheduling.Application;

/// <summary>
/// What auditors claim after a visit, and the decision of Operations on each claim (SRS FR-VIS-05, 06).
/// A claim always has a receipt, and a rejected one is never reopened: the auditor claims again.
/// </summary>
public sealed class ExpenseService(
    IAuditRepository audits,
    IVisitRepository visits,
    IExpenseRepository expenses,
    IPayableRepository payables,
    PayableIntake intake,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingReader reader,
    SchedulingAccess access,
    IAuditorRoster roster,
    IFileStore files,
    IValidator<ExpenseRequest> validator,
    IAuditTrail audit)
{
    public const string ExpenseSeries = "EX";
    private const string EntityType = "Expense";
    private const string FileField = "file";

    public async Task<Result<ExpenseListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Expenses.Read, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        return new ExpenseListResponse(
            await ToLinesAsync(await expenses.ListAsync(cancellationToken), cancellationToken),
            await access.MayAsync(Permissions.Expenses.Approve, cancellationToken));
    }

    /// <summary>The signed-in auditor's own claims, and the audits they can claim for.</summary>
    public async Task<Result<MyExpensesResponse>> MineAsync(CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { } me)
        {
            return SchedulingErrors.NotAnAuditor;
        }

        var visited = (await visits.ListForAuditorAsync(me.Id, cancellationToken)).Select(v => v.AuditId).ToHashSet();
        var settled = (await payables.ListForAuditorAsync(me.Id, cancellationToken))
            .Where(p => p.Status != PayableStatus.Raised)
            .Select(p => p.AuditId)
            .ToHashSet();
        var open = (await audits.ListForAuditorAsync(me.Id, cancellationToken))
            .Where(a => visited.Contains(a.Id) && a.Schedule is not null && a.Status != AuditStatus.Closed && !settled.Contains(a.Id))
            .OrderByDescending(a => a.Schedule!.FirstDay)
            .ToList();
        var names = await reader.NamesAsync(open, [], cancellationToken);
        return new MyExpensesResponse(
            await ToLinesAsync(await expenses.ListForAuditorAsync(me.Id, cancellationToken), cancellationToken),
            [.. open.Select(a => new ExpenseAuditOption(a.Id, names.Facility(a), a.Number, a.Schedule!.FirstDay))],
            access.Today);
    }

    public async Task<Result<ExpenseLine>> SubmitAsync(ExpenseRequest request, UploadFile? receipt, CancellationToken cancellationToken)
    {
        if (await roster.FindByUserAsync(access.UserId, cancellationToken) is not { } me)
        {
            return SchedulingErrors.NotAnAuditor;
        }

        var checkedRequest = await validator.ValidateAsync(request, cancellationToken);
        if (!checkedRequest.IsValid)
        {
            return Error.Validation(
                "request.invalid",
                "Some fields need your attention.",
                checkedRequest.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        if (receipt is null)
        {
            return SchedulingErrors.Field("expenses.receipt_required", FileField, "Attach the receipt or ticket.");
        }

        if (UploadRules.Check(receipt, FileField) is { } badFile)
        {
            return badFile;
        }

        if (request.SpentOn > access.Today)
        {
            return SchedulingErrors.Field("expenses.future", "spentOn", "Choose today or an earlier date.");
        }

        // Claims are for audits the auditor has arrived at, until they are closed.
        var auditId = request.AuditId!.Value;
        if (await audits.FindAsync(auditId, cancellationToken) is not { } found
            || found.AuditorId != me.Id
            || found.Status == AuditStatus.Closed
            || await visits.FindForAuditAsync(auditId, cancellationToken) is null)
        {
            return SchedulingErrors.Field("expenses.audit", "auditId", "Choose one of your audits that you have checked in to and that is not closed.");
        }

        // What is owed for an audit is fixed when Operations approves it, so later claims cannot be paid.
        if (found.IsAfterFieldwork)
        {
            await intake.RefreshAsync(cancellationToken);
        }

        var payable = await payables.FindForAuditAsync(auditId, cancellationToken);
        if (payable is { Status: not PayableStatus.Raised })
        {
            return SchedulingErrors.Field("expenses.settled", "auditId", "The payment for this audit is already approved. Ask Operations about expenses that are missing.");
        }

        payable?.Mark();
        var stored = await files.SaveAsync(receipt.Content, receipt.FileName, receipt.ContentType, cancellationToken);
        var expense = Expense.Submit(
            Expense.NumberFor(await audits.NextNumberAsync(ExpenseSeries, 0, cancellationToken)),
            found.Id,
            me.Id,
            new ExpenseDetails(
                Enum.Parse<ExpenseType>(request.Type!), request.SpentOn!.Value, request.Amount!.Value, request.Description!.Trim(),
                request.From?.Trim(), request.To?.Trim(), request.Kilometres),
            stored.Id,
            stored.FileName,
            access.Now);
        expenses.Add(expense);
        if (!await unitOfWork.TrySaveNewAsync(cancellationToken))
        {
            return SchedulingErrors.ChangedMeanwhile;
        }

        await audit.WriteAsync(
            new AuditRecord(
                "Create", EntityType, expense.Number, expense.Id,
                $"{expense.Type} expense of {Expense.Currency} {expense.Amount:0.00} submitted by {me.FullName} for {found.Number}."),
            cancellationToken);
        return (await ToLinesAsync([expense], cancellationToken))[0];
    }

    public async Task<Result<ExpenseLine>> ApproveAsync(Guid id, CancellationToken cancellationToken)
    {
        var loaded = await LoadForDecisionAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var expense = loaded.Value;
        if (!expense.Approve(access.UserId, access.Now))
        {
            return SchedulingErrors.ExpenseDecided;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Approve", EntityType, expense.Number, expense.Id, "Expense approved."), cancellationToken);
        return (await ToLinesAsync([expense], cancellationToken))[0];
    }

    /// <summary>Approves every given claim that still waits. Claims already decided are left as they are.</summary>
    public async Task<Result<ApprovedExpensesResponse>> ApproveManyAsync(ApproveExpensesRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Expenses.Approve, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var approved = (await expenses.FindManyAsync([.. request.Ids!.Distinct()], cancellationToken))
            .Where(e => e.Approve(access.UserId, access.Now))
            .ToList();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var expense in approved)
        {
            await audit.WriteAsync(new AuditRecord("Approve", EntityType, expense.Number, expense.Id, "Expense approved."), cancellationToken);
        }

        return new ApprovedExpensesResponse(approved.Count);
    }

    public async Task<Result<ExpenseLine>> RejectAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        var loaded = await LoadForDecisionAsync(id, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error!;
        }

        var expense = loaded.Value;
        var reason = request.Reason!.Trim();
        if (!expense.Reject(reason, access.UserId, access.Now))
        {
            return SchedulingErrors.ExpenseDecided;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, expense.Number, expense.Id, "Expense rejected.", reason), cancellationToken);
        return (await ToLinesAsync([expense], cancellationToken))[0];
    }

    /// <summary>The receipt, for the office and for the auditor who claimed.</summary>
    public async Task<Result<StoredFileContent>> OpenReceiptAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await expenses.FindAsync(id, cancellationToken) is not { } expense)
        {
            return SchedulingErrors.ExpenseNotFound;
        }

        if (!await access.MayAsync(Permissions.Expenses.Read, cancellationToken)
            && (await roster.FindByUserAsync(access.UserId, cancellationToken))?.Id != expense.AuditorId)
        {
            return SchedulingErrors.ExpenseNotFound;
        }

        return await files.OpenAsync(expense.ReceiptFileId, cancellationToken) is { } content ? content : SchedulingErrors.ReceiptNotFound;
    }

    private async Task<Result<Expense>> LoadForDecisionAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Expenses.Approve, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        return await expenses.FindAsync(id, cancellationToken) is { } expense ? expense : SchedulingErrors.ExpenseNotFound;
    }

    private async Task<IReadOnlyList<ExpenseLine>> ToLinesAsync(IReadOnlyList<Expense> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var found = (await audits.FindManyAsync([.. items.Select(e => e.AuditId).Distinct()], cancellationToken)).ToDictionary(a => a.Id);
        var names = await reader.NamesAsync([.. found.Values], [.. items.Select(e => e.AuditorId)], cancellationToken);
        return [.. items.Where(e => found.ContainsKey(e.AuditId)).Select(e => VisitReader.ToLine(e, found[e.AuditId], names))];
    }
}
