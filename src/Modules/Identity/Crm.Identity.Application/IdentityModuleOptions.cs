using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Crm.Identity.Application;

/// <summary>Deployment settings for the identity module, bound from the "Identity" configuration section.</summary>
public sealed class IdentityModuleOptions
{
    public const string SectionName = "Identity";

    [Required, ValidateObjectMembers]
    public JwtOptions Jwt { get; init; } = new();

    [Required, ValidateObjectMembers]
    public MfaOptions Mfa { get; init; } = new();

    /// <summary>Starting values for the security policy. Administrators change the live values in the application.</summary>
    [Required]
    public PolicyDefaultOptions PolicyDefaults { get; init; } = new();

    /// <summary>Base address of the web application, used to build links in emails.</summary>
    [Required]
    public Uri WebBaseUrl { get; init; } = new("http://localhost:3000");

    /// <summary>
    /// Seconds during which an already used refresh token is still accepted, so that two
    /// simultaneous refreshes from the same client do not end the session.
    /// </summary>
    [Range(0, 120)]
    public int RefreshReuseGraceSeconds { get; init; } = 20;

    /// <summary>Created as an invited administrator when the database has no users.</summary>
    [ValidateObjectMembers]
    public BootstrapAdminOptions? BootstrapAdmin { get; init; }

    public sealed class JwtOptions
    {
        [Required]
        public string Issuer { get; init; } = "bp-audit-crm";

        [Required]
        public string Audience { get; init; } = "bp-audit-crm-api";

        /// <summary>Secret for signing tokens. At least 32 bytes; supplied from a secret store, never from source control.</summary>
        [Required, MinLength(32)]
        public string SigningKey { get; init; } = string.Empty;

        [Range(1, 60)]
        public int AccessTokenMinutes { get; init; } = 5;
    }

    public sealed class MfaOptions
    {
        /// <summary>Name shown in the authenticator app.</summary>
        [Required]
        public string Issuer { get; init; } = "Blue Planet Assurance";

        [Range(1, 30)]
        public int ChallengeMinutes { get; init; } = 5;

        [Range(4, 20)]
        public int RecoveryCodeCount { get; init; } = 10;
    }

    public sealed class PolicyDefaultOptions
    {
        public int MfaRememberDeviceDays { get; init; } = 30;

        public int SessionIdleTimeoutMinutes { get; init; } = 30;

        public int SessionLifetimeHours { get; init; } = 12;
    }

    public sealed class BootstrapAdminOptions
    {
        [Required, EmailAddress]
        public string Email { get; init; } = string.Empty;

        [Required]
        public string FullName { get; init; } = "Administrator";

        /// <summary>
        /// Development only. When set, the administrator is created active with this password
        /// instead of receiving an invitation. Refused in any other environment.
        /// </summary>
        public string? Password { get; init; }
    }
}
