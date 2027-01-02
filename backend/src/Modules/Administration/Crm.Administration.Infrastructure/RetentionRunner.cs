using Crm.Administration.Application;
using Crm.Administration.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Retention;
using Microsoft.Extensions.Logging;

namespace Crm.Administration.Infrastructure;

/// <summary>Applies the retention rules, at most once a day for each. Started by the nightly job.</summary>
public sealed class RetentionRunner(
    IAdministrationRepository repository, IEnumerable<IRetentionTask> tasks, AdministrationAccess access, IAuditTrail audit, ILogger<RetentionRunner> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var policy in await repository.ListPoliciesAsync(cancellationToken))
        {
            if (!await repository.TryStartAsync(policy, access.Today, cancellationToken))
            {
                continue;
            }

            try
            {
                var before = AdministrationAccess.StartOf(policy.CutOff(access.Today));
                var removed = 0;
                foreach (var task in tasks.Where(t => t.Kind == policy.Kind))
                {
                    removed += await task.RunAsync(before, policy.Action == RetentionAction.Anonymise, cancellationToken);
                }

                policy.Finish(removed);
                await repository.SaveChangesAsync(cancellationToken);
                if (removed > 0)
                {
                    await audit.WriteAsync(
                        new AuditRecord(
                            "Delete", "Retention", RetentionPolicy.NameOf(policy.Kind), policy.Id,
                            $"{removed} {(policy.Action == RetentionAction.Delete ? "removed" : "anonymised")}, from before {policy.CutOff(access.Today):dd MMM yyyy}."),
                        cancellationToken);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One kind that fails must not keep the others from running.
                logger.LogError(exception, "Retention failed for {Kind}", policy.Kind);
            }
        }
    }
}
