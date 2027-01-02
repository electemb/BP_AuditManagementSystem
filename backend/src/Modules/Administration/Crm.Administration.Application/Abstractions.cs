using Crm.Administration.Domain;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Administration.Application;

public interface IAdministrationRepository
{
    /// <summary>Every template in its order. Read-only.</summary>
    Task<IReadOnlyList<MessageTemplate>> ListTemplatesAsync(CancellationToken cancellationToken);

    Task<MessageTemplate?> FindTemplateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every retention rule in its order, tracked.</summary>
    Task<IReadOnlyList<RetentionPolicy>> ListPoliciesAsync(CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <returns>False when another server started the same work a moment earlier.</returns>
    Task<bool> TryStartAsync(RetentionPolicy policy, DateOnly today, CancellationToken cancellationToken);
}

/// <summary>What the signed-in user may do here, and the business date.</summary>
public sealed class AdministrationAccess(ICurrentUser currentUser, IPermissionService permissions, TimeProvider clock)
{
    /// <summary>The business runs on India time, which has no daylight saving.</summary>
    public static readonly TimeSpan BusinessOffset = new(5, 30, 0);

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(Now.ToOffset(BusinessOffset).DateTime);

    public static DateTimeOffset StartOf(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), BusinessOffset).ToUniversalTime();

    public async ValueTask<bool> MayAsync(string permission, CancellationToken cancellationToken) =>
        await permissions.GetScopeAsync(currentUser.Roles, permission, cancellationToken) == PermissionScope.All;
}

public static class AdministrationErrors
{
    public static readonly Error TemplateNotFound = Error.NotFound("templates.not_found", "This template no longer exists.");

    public static readonly Error PolicyNotFound = Error.NotFound("retention.not_found", "This rule no longer exists.");

    public static Error Field(string code, string field, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { [field] = [message] });
}
