using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Billing;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Billing;

/// <summary>The organisation's own bank accounts, kept by an Admin and printed on proformas.</summary>
public sealed class BankAccountService(IBillingRepository billing, IClientsUnitOfWork unitOfWork, ClientAccess access, IAuditTrail audit)
{
    private const string EntityType = "Bank account";

    public async Task<IReadOnlyList<BankAccountResponse>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await billing.ListBankAccountsAsync(cancellationToken)).Select(ToResponse)];

    public async Task<Result<BankAccountResponse>> CreateAsync(BankAccountRequest request, CancellationToken cancellationToken)
    {
        var account = BankAccount.Create(ToDetails(request), access.Now);
        billing.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Create", account, "Bank account added.", cancellationToken);
        return ToResponse(account);
    }

    public async Task<Result<BankAccountResponse>> UpdateAsync(Guid id, BankAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await billing.FindBankAccountAsync(id, cancellationToken);
        if (account is null)
        {
            return ClientsErrors.BankAccountNotFound;
        }

        account.Update(ToDetails(request));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Update", account, "Bank account changed.", cancellationToken);
        return ToResponse(account);
    }

    /// <summary>Receipts keep the name of the account they were paid into, so an account can always be removed.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await billing.FindBankAccountAsync(id, cancellationToken);
        if (account is null)
        {
            return ClientsErrors.BankAccountNotFound;
        }

        billing.Remove(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Delete", account, "Bank account removed.", cancellationToken);
        return Result.Success();
    }

    internal static BankAccountResponse ToResponse(BankAccount account) => new(
        account.Id, account.BankName, account.AccountName, account.AccountNumber, account.Ifsc, account.Swift, account.Currency);

    private static BankAccountDetails ToDetails(BankAccountRequest request) => new(
        request.BankName, request.AccountName, request.AccountNumber, request.Ifsc, request.Swift, request.Currency);

    private Task WriteAsync(string action, BankAccount account, string detail, CancellationToken cancellationToken) =>
        audit.WriteAsync(new AuditRecord(action, EntityType, account.BankName, account.Id, detail), cancellationToken);
}
