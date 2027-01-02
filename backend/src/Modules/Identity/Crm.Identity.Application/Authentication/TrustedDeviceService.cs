using Crm.Identity.Application.Abstractions;
using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Devices;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Policies;
using Crm.SharedKernel.Results;

namespace Crm.Identity.Application.Authentication;

/// <summary>
/// "Remember this device": lets a device skip the two-factor step for the number of days the
/// administrator has set in the security policy.
/// </summary>
public sealed class TrustedDeviceService(
    ITrustedDeviceRepository devices,
    ISecurityPolicyRepository policies,
    ISecretGenerator secrets,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <summary>
    /// Trusts the device and returns the token it must keep, or null when the policy has the
    /// option turned off. Does not save: the caller commits it with the sign-in.
    /// </summary>
    public async Task<TrustedDeviceGrant?> RememberAsync(
        Guid userId, ClientContext client, string? deviceName, CancellationToken cancellationToken)
    {
        var policy = await policies.GetAsync(cancellationToken);
        if (!policy.CanRememberDevices)
        {
            return null;
        }

        var secret = secrets.Generate();
        var device = TrustedDevice.Remember(
            userId,
            secret.Hash,
            string.IsNullOrWhiteSpace(deviceName) ? DeviceNames.FromUserAgent(client.UserAgent) : deviceName,
            client.IpAddress,
            clock.GetUtcNow(),
            policy.MfaRememberDeviceDays);

        devices.Add(device);
        events.Record(SecurityEventType.DeviceTrusted, userId, client, detail: device.Name);
        return new TrustedDeviceGrant(secret.Value, device.ExpiresAt);
    }

    /// <summary>
    /// True when the token identifies a device this user may still skip two-factor on.
    /// Shortening the policy takes effect at once: a device remembered longer ago than the
    /// current number of days is no longer trusted. Does not save.
    /// </summary>
    public async Task<bool> TryUseAsync(
        Guid userId, string? deviceToken, ClientContext client, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(deviceToken))
        {
            return false;
        }

        var policy = await policies.GetAsync(cancellationToken);
        if (!policy.CanRememberDevices)
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var device = await devices.FindByTokenHashAsync(secrets.Hash(deviceToken), cancellationToken);
        if (device is null || device.UserId != userId || !device.IsValid(now) || TrustedUntil(device, policy) <= now)
        {
            return false;
        }

        device.RecordUse(client.IpAddress, now);
        return true;
    }

    /// <summary>Devices that still skip the code step, with the date each one stops doing so under the current policy.</summary>
    public async Task<IReadOnlyList<TrustedDeviceResponse>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var policy = await policies.GetAsync(cancellationToken);
        if (!policy.CanRememberDevices)
        {
            return [];
        }

        var now = clock.GetUtcNow();
        var valid = await devices.ListValidAsync(userId, now, cancellationToken);
        return
        [
            .. valid
                .Select(d => (Device: d, TrustedUntil: TrustedUntil(d, policy)))
                .Where(x => x.TrustedUntil > now)
                .Select(x => new TrustedDeviceResponse(
                    x.Device.Id, x.Device.Name, x.Device.IpAddress, x.Device.CreatedAt, x.Device.LastUsedAt, x.TrustedUntil)),
        ];
    }

    public async Task<Result> RevokeAsync(
        Guid userId, Guid deviceId, ClientContext client, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var device = await devices.FindAsync(deviceId, userId, cancellationToken);
        if (device is null || !device.IsValid(now))
        {
            return IdentityErrors.DeviceNotFound;
        }

        device.Revoke(now);
        events.Record(SecurityEventType.DeviceRevoked, userId, client, detail: device.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>
    /// The earlier of the date promised when the device was remembered and the date the
    /// current policy allows, so that shortening the policy applies to devices already remembered.
    /// </summary>
    private static DateTimeOffset TrustedUntil(TrustedDevice device, SecurityPolicy policy)
    {
        var allowedByPolicy = device.CreatedAt.AddDays(policy.MfaRememberDeviceDays);
        return allowedByPolicy < device.ExpiresAt ? allowedByPolicy : device.ExpiresAt;
    }

    /// <summary>Stops trusting every device of the user. Does not save.</summary>
    public async Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        foreach (var device in await devices.ListValidAsync(userId, now, cancellationToken))
        {
            device.Revoke(now);
        }
    }
}

/// <summary>Turns a User-Agent header into a label a person recognises.</summary>
public static class DeviceNames
{
    private static readonly (string Token, string Name)[] Browsers =
    [
        ("Edg/", "Edge"), ("OPR/", "Opera"), ("Firefox/", "Firefox"), ("Chrome/", "Chrome"), ("Safari/", "Safari"),
    ];

    private static readonly (string Token, string Name)[] Platforms =
    [
        ("iPhone", "iPhone"), ("iPad", "iPad"), ("Android", "Android"), ("Windows", "Windows"),
        ("Mac OS X", "macOS"), ("Linux", "Linux"),
    ];

    public static string FromUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "Unknown device";
        }

        var browser = Find(Browsers, userAgent);
        var platform = Find(Platforms, userAgent);
        return (browser, platform) switch
        {
            (not null, not null) => $"{browser} on {platform}",
            (not null, null) => browser,
            (null, not null) => platform,
            _ => "Unknown device",
        };
    }

    private static string? Find((string Token, string Name)[] candidates, string userAgent)
    {
        foreach (var (token, name) in candidates)
        {
            if (userAgent.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }

        return null;
    }
}
