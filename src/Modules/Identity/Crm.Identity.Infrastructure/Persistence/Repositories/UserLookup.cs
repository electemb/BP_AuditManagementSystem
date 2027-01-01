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
}
