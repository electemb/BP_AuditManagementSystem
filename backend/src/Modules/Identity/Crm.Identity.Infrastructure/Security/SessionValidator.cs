using Crm.Identity.Application.Abstractions;
using Crm.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Crm.Identity.Infrastructure.Security;

/// <summary>
/// Checks on every request that the access token's session has not been revoked. The answer is
/// cached briefly in memory; a revocation on this instance clears it at once. With several API
/// instances, another instance may honour a revoked session for up to <see cref="CacheFor"/>.
/// </summary>
internal sealed class SessionValidator(CrmIdentityDbContext db, IMemoryCache cache, TimeProvider clock)
    : ISessionValidator
{
    internal static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(15);

    public async ValueTask<bool> IsActiveAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(Key(sessionId), out bool cached))
        {
            return cached;
        }

        var now = clock.GetUtcNow();
        var active = await db.Sessions.AsNoTracking().AnyAsync(
            s => s.Id == sessionId && s.RevokedAt == null && s.IdleExpiresAt > now && s.AbsoluteExpiresAt > now,
            cancellationToken);

        cache.Set(Key(sessionId), active, CacheFor);
        return active;
    }

    public void Invalidate(Guid sessionId) => cache.Remove(Key(sessionId));

    private static string Key(Guid sessionId) => $"identity:session:{sessionId}";
}
