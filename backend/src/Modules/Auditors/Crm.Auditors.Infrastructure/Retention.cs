using Crm.Auditors.Infrastructure.Persistence;
using Crm.SharedKernel.Retention;
using Microsoft.EntityFrameworkCore;

namespace Crm.Auditors.Infrastructure;

/// <summary>Removes the bank details of auditors who left long ago.</summary>
internal sealed class BankDetailsRetention(AuditorsDbContext db) : IRetentionTask
{
    private static readonly TimeSpan BusinessOffset = new(5, 30, 0);

    public RetentionKind Kind => RetentionKind.AuditorBankDetails;

    public Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken)
    {
        var day = DateOnly.FromDateTime(before.ToOffset(BusinessOffset).DateTime);
        return db.Auditors.Where(a => a.EndedOn < day && a.ProtectedAccountNumber != null).ExecuteUpdateAsync(
            a => a.SetProperty(x => x.BankName, (string?)null).SetProperty(x => x.Ifsc, (string?)null).SetProperty(x => x.ProtectedAccountNumber, (string?)null)
                .SetProperty(x => x.AccountTail, (string?)null).SetProperty(x => x.AccountLength, 0),
            cancellationToken);
    }
}
