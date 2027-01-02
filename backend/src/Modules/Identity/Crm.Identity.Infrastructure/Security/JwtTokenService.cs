using System.Text;
using Crm.Identity.Application;
using Crm.Identity.Application.Abstractions;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;
using Crm.Web.Common.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Crm.Identity.Infrastructure.Security;

/// <summary>
/// Issues signed JWTs. Access tokens and MFA challenges use different audiences, so one can
/// never be accepted in place of the other.
/// </summary>
internal sealed class JwtTokenService(IOptions<IdentityModuleOptions> options, TimeProvider clock) : ITokenService
{
    private const string PurposeClaim = "purpose";
    private const string ChallengeAudienceSuffix = ":mfa-challenge";

    private readonly IdentityModuleOptions.JwtOptions _jwt = options.Value.Jwt;
    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    public static SymmetricSecurityKey CreateSigningKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));

    public AccessToken CreateAccessToken(User user, IEnumerable<string> roles, UserSession session)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(_jwt.AccessTokenMinutes);
        if (expiresAt > session.AbsoluteExpiresAt)
        {
            expiresAt = session.AbsoluteExpiresAt;
        }

        var claims = new Dictionary<string, object>
        {
            [CrmClaimTypes.Subject] = user.Id.ToString(),
            [CrmClaimTypes.SessionId] = session.Id.ToString(),
            [CrmClaimTypes.Email] = user.Email!,
            [CrmClaimTypes.Name] = user.FullName,
            [CrmClaimTypes.UserType] = user.UserType.ToString(),
            [CrmClaimTypes.Role] = roles.ToArray(),
            [CrmClaimTypes.AuthenticationMethod] = session.AuthenticationMethods.Split(' '),
            [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7(now).ToString(),
        };

        return new AccessToken(Sign(claims, _jwt.Audience, now, expiresAt), expiresAt);
    }

    public ChallengeToken CreateMfaChallenge(Guid userId, MfaChallengePurpose purpose)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(options.Value.Mfa.ChallengeMinutes);
        var claims = new Dictionary<string, object>
        {
            [CrmClaimTypes.Subject] = userId.ToString(),
            [PurposeClaim] = purpose.ToString(),
        };

        return new ChallengeToken(Sign(claims, _jwt.Audience + ChallengeAudienceSuffix, now, expiresAt), expiresAt);
    }

    public async ValueTask<Guid?> ValidateMfaChallengeAsync(string token, MfaChallengePurpose purpose)
    {
        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = _jwt.Issuer,
            ValidAudience = _jwt.Audience + ChallengeAudienceSuffix,
            IssuerSigningKey = CreateSigningKey(_jwt.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.Zero,
            LifetimeValidator = (_, expires, _, _) => expires is not null && expires > clock.GetUtcNow().UtcDateTime,
        });

        if (!result.IsValid
            || !result.Claims.TryGetValue(PurposeClaim, out var actualPurpose)
            || !string.Equals(actualPurpose as string, purpose.ToString(), StringComparison.Ordinal)
            || !result.Claims.TryGetValue(CrmClaimTypes.Subject, out var subject)
            || !Guid.TryParse(subject as string, out var userId))
        {
            return null;
        }

        return userId;
    }

    private string Sign(Dictionary<string, object> claims, string audience, DateTimeOffset now, DateTimeOffset expiresAt) =>
        _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                CreateSigningKey(_jwt.SigningKey), SecurityAlgorithms.HmacSha256),
        });
}
