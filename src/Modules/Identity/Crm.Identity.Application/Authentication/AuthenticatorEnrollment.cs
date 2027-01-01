using System.Text;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Crm.Identity.Application.Authentication;

/// <summary>
/// Sets up an authenticator app (TOTP) for a user. Shared by first sign-in, where the role
/// demands it, and the account page, where the user chooses it.
/// </summary>
public sealed class AuthenticatorEnrollment(UserManager<User> users, IOptions<IdentityModuleOptions> options)
{
    /// <summary>
    /// The key to load into the authenticator app. Repeated calls return the same key until
    /// enrollment is confirmed, so a page refresh does not invalidate a QR code already scanned.
    /// </summary>
    public async Task<MfaSetupResponse> GetSetupAsync(User user)
    {
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user)
                ?? throw new InvalidOperationException("The authenticator key could not be created.");
        }

        var issuer = options.Value.Mfa.Issuer;
        var uri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(user.Email!)}"
            + $"?secret={key}&issuer={Uri.EscapeDataString(issuer)}&digits=6";
        return new MfaSetupResponse(FormatKey(key), uri);
    }

    /// <summary>Turns two-factor on once the user proves the app is set up. Returns one-time recovery codes.</summary>
    public async Task<Result<IReadOnlyList<string>>> ConfirmAsync(User user, string code)
    {
        if (!await VerifyCodeAsync(user, code))
        {
            return IdentityErrors.InvalidMfaCode;
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        return Result<IReadOnlyList<string>>.Success(await GenerateRecoveryCodesAsync(user));
    }

    public Task<bool> VerifyCodeAsync(User user, string code) =>
        users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, NormaliseCode(code));

    public async Task<IReadOnlyList<string>> GenerateRecoveryCodesAsync(User user)
    {
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, options.Value.Mfa.RecoveryCodeCount);
        return codes is null ? [] : [.. codes];
    }

    /// <summary>People type codes as "123 456" or "123-456".</summary>
    public static string NormaliseCode(string code) =>
        (code ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

    private static string FormatKey(string key)
    {
        var formatted = new StringBuilder(key.Length + (key.Length / 4));
        for (var i = 0; i < key.Length; i++)
        {
            if (i > 0 && i % 4 == 0)
            {
                formatted.Append(' ');
            }

            formatted.Append(char.ToLowerInvariant(key[i]));
        }

        return formatted.ToString();
    }
}
