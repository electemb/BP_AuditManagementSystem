using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Crm.Identity.Application.Abstractions;

namespace Crm.Identity.Infrastructure.Security;

/// <summary>
/// 256-bit random secrets, stored as SHA-256 hashes. A fast hash is right here: the input is
/// random, not a password, so it cannot be guessed and needs no key stretching.
/// </summary>
internal sealed class SecretGenerator : ISecretGenerator
{
    private const int SecretBytes = 32;

    public GeneratedSecret Generate()
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretBytes));
        return new GeneratedSecret(value, Hash(value));
    }

    public string Hash(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
