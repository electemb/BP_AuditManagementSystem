namespace Crm.Identity.Domain.Devices;

/// <summary>
/// A device on which the user passed two-factor authentication and chose "remember this
/// device". Until it expires or is revoked, signing in from it needs only the password.
/// The device holds a random token; only its hash is stored here.
/// </summary>
public sealed class TrustedDevice
{
    public const int NameMaxLength = 120;
    public const int TokenHashLength = 64;

    private TrustedDevice()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>A label the user recognises, such as "Chrome on macOS".</summary>
    public string Name { get; private set; } = string.Empty;

    public string? IpAddress { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset LastUsedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static TrustedDevice Remember(
        Guid userId, string tokenHash, string? name, string? ipAddress, DateTimeOffset now, int rememberForDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        ArgumentOutOfRangeException.ThrowIfLessThan(rememberForDays, 1);

        var label = string.IsNullOrWhiteSpace(name) ? "Unknown device" : name.Trim();
        return new TrustedDevice
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            TokenHash = tokenHash,
            Name = label.Length > NameMaxLength ? label[..NameMaxLength] : label,
            IpAddress = ipAddress,
            CreatedAt = now,
            LastUsedAt = now,
            ExpiresAt = now.AddDays(rememberForDays),
        };
    }

    public bool IsValid(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void RecordUse(string? ipAddress, DateTimeOffset now)
    {
        LastUsedAt = now;
        IpAddress = ipAddress ?? IpAddress;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
