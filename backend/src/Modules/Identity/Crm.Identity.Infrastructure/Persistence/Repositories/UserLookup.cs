using Crm.SharedKernel.Retention;
using Crm.Identity.Contracts.Directory;
using Crm.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Crm.Identity.Infrastructure.Persistence.Repositories;

internal sealed class UserLookup(CrmIdentityDbContext db) : IUserLookup
{
    public async Task<IReadOnlyList<UserSummary>> ListActiveInRoleAsync(string role, CancellationToken cancellationToken)
    {
        var normalised = role.Trim().ToUpperInvariant();
        return await (
            from user in db.Users.AsNoTracking()
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            join r in db.Roles on userRole.RoleId equals r.Id
            where r.NormalizedName == normalised && user.Status == UserStatus.Active
            orderby user.FullName
            select new UserSummary(user.Id, user.FullName)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetRolesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var held = await (
            from userRole in db.UserRoles.AsNoTracking()
            join role in db.Roles on userRole.RoleId equals role.Id
            where userIds.Contains(userRole.UserId)
            select new { userRole.UserId, role.Name }).ToListAsync(cancellationToken);
        return held.GroupBy(h => h.UserId).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(h => h.Name).Order()));
    }
}

/// <summary>Sign-ins and account changes, for the audit log screen.</summary>
internal sealed class SecurityLog(CrmIdentityDbContext db) : ISecurityLog
{
    public async Task<IReadOnlyList<SecurityLogLine>> ListAsync(DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken cancellationToken) =>
        [
            .. (await db.SecurityEvents.AsNoTracking()
                .Where(e => e.OccurredAt >= from && e.OccurredAt < until)
                .OrderByDescending(e => e.OccurredAt)
                .Take(limit)
                .ToListAsync(cancellationToken))
            .Select(e => new SecurityLogLine(e.Id, e.OccurredAt, e.Type.ToString(), e.UserId, e.ActorId, e.Email, e.IpAddress, e.Detail)),
        ];
}

/// <summary>Sign-ins are part of the audit log, so they are kept as long.</summary>
internal sealed class SecurityEventRetention(CrmIdentityDbContext db) : IRetentionTask
{
    public RetentionKind Kind => RetentionKind.AuditLog;

    public Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken) =>
        db.SecurityEvents.Where(e => e.OccurredAt < before).ExecuteDeleteAsync(cancellationToken);
}
