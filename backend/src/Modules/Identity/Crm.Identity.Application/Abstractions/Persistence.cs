using Crm.Identity.Domain.Devices;
using Crm.Identity.Domain.Policies;
using Crm.Identity.Domain.Roles;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;

namespace Crm.Identity.Application.Abstractions;

/// <summary>Commits everything changed during the current request in one transaction.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ISessionRepository
{
    void Add(UserSession session);

    /// <summary>The refresh token with this hash, with its session loaded.</summary>
    Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken);

    Task<UserSession?> FindAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserSession>> ListActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface ITrustedDeviceRepository
{
    void Add(TrustedDevice device);

    Task<TrustedDevice?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<TrustedDevice?> FindAsync(Guid deviceId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TrustedDevice>> ListValidAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IRoleRepository
{
    /// <summary>All roles with their permissions, ordered by name. Read-only.</summary>
    Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> FindByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken);
}

public interface ISecurityPolicyRepository
{
    /// <summary>The single policy row, tracked so that changes are saved by the unit of work.</summary>
    Task<SecurityPolicy> GetAsync(CancellationToken cancellationToken);
}

public sealed record UserListItem(User User, IReadOnlyList<string> Roles);

public interface IUserDirectory
{
    /// <summary>A page of users matching <paramref name="search"/> on name or email, newest first.</summary>
    Task<(IReadOnlyList<UserListItem> Items, int Total)> SearchAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken);
}
