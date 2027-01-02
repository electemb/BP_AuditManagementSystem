using Crm.Identity.Application.Abstractions;
using Crm.Identity.Domain.Devices;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Policies;
using Crm.Identity.Domain.Roles;
using Crm.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;

namespace Crm.Identity.Infrastructure.Persistence.Repositories;

internal sealed class SessionRepository(CrmIdentityDbContext db) : ISessionRepository
{
    public void Add(UserSession session) => db.Sessions.Add(session);

    public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.Include(t => t.Session).SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public Task<UserSession?> FindAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken) =>
        db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<UserSession>> ListActiveAsync(
        Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.IdleExpiresAt > now && s.AbsoluteExpiresAt > now)
            .OrderByDescending(s => s.LastActivityAt)
            .ToListAsync(cancellationToken);
}

internal sealed class TrustedDeviceRepository(CrmIdentityDbContext db) : ITrustedDeviceRepository
{
    public void Add(TrustedDevice device) => db.TrustedDevices.Add(device);

    public Task<TrustedDevice?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.TrustedDevices.SingleOrDefaultAsync(d => d.TokenHash == tokenHash, cancellationToken);

    public Task<TrustedDevice?> FindAsync(Guid deviceId, Guid userId, CancellationToken cancellationToken) =>
        db.TrustedDevices.SingleOrDefaultAsync(d => d.Id == deviceId && d.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<TrustedDevice>> ListValidAsync(
        Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.TrustedDevices
            .Where(d => d.UserId == userId && d.RevokedAt == null && d.ExpiresAt > now)
            .OrderByDescending(d => d.LastUsedAt)
            .ToListAsync(cancellationToken);
}

internal sealed class RoleRepository(CrmIdentityDbContext db) : IRoleRepository
{
    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().Include(r => r.Permissions).OrderBy(r => r.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Role>> FindByNamesAsync(
        IReadOnlyCollection<string> names, CancellationToken cancellationToken)
    {
        if (names.Count == 0)
        {
            return [];
        }

        var normalised = names.Select(n => n.Trim().ToUpperInvariant()).ToArray();
        return await db.Roles.AsNoTracking()
            .Where(r => normalised.Contains(r.NormalizedName!))
            .ToListAsync(cancellationToken);
    }
}

internal sealed class SecurityPolicyRepository(CrmIdentityDbContext db) : ISecurityPolicyRepository
{
    public async Task<SecurityPolicy> GetAsync(CancellationToken cancellationToken) =>
        await db.SecurityPolicies.FindAsync([SecurityPolicy.SingletonId], cancellationToken)
        ?? throw new InvalidOperationException("The security policy has not been seeded.");
}

internal sealed class UserDirectory(CrmIdentityDbContext db) : IUserDirectory
{
    public async Task<(IReadOnlyList<UserListItem> Items, int Total)> SearchAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim().Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern, "\\") || EF.Functions.ILike(u.Email!, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var ids = users.Select(u => u.Id).ToArray();
        var roleNames = await (
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            where ids.Contains(userRole.UserId)
            select new { userRole.UserId, role.Name }).ToListAsync(cancellationToken);
        var rolesByUser = roleNames.ToLookup(r => r.UserId, r => r.Name!);

        return ([.. users.Select(u => new UserListItem(u, [.. rolesByUser[u.Id]]))], total);
    }
}

internal sealed class SecurityEventLog(CrmIdentityDbContext db, TimeProvider clock) : ISecurityEventLog
{
    public void Record(
        SecurityEventType type,
        Guid? userId,
        ClientContext? client = null,
        string? email = null,
        Guid? actorId = null,
        string? detail = null) =>
        db.SecurityEvents.Add(SecurityEvent.Record(
            type, userId, clock.GetUtcNow(), email, actorId, client?.IpAddress, client?.UserAgent, detail));
}
