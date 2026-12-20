using System.Globalization;
using Leave.Api.Data;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Leave.Api.Auth;

/// <summary>
/// Issues signed, not encrypted, credentials. Keep private profile and leave details out of the claims.
/// </summary>
/// <param name="key">The server-only signing key.</param>
/// <param name="clock">The source of UTC instants.</param>
public sealed class JwtTokenService(SymmetricSecurityKey key, TimeProvider clock)
{
    /// <summary>The sole cookie inspected by the authentication handler.</summary>
    internal const string CookieName = "leave_auth";
    /// <summary>The authority the validator expects to have issued the token.</summary>
    internal const string Issuer = "leave-api";
    /// <summary>The intended recipient checked during validation.</summary>
    internal const string Audience = "leave-api";
    /// <summary>The claim carrying the stable account key.</summary>
    internal const string SubjectClaim = "sub";
    /// <summary>The claim read by role-based policies without automatic name mapping.</summary>
    internal const string RoleClaim = "role";
    /// <summary>The signing algorithm also explicitly allowed by the validator.</summary>
    internal const string Algorithm = SecurityAlgorithms.HmacSha256;

    /// <summary>Creates a fixed one-hour credential for an authenticated account.</summary>
    /// <param name="user">The account accepted by password verification.</param>
    /// <returns>The cookie value and matching UTC expiry. The value must not be returned as JSON.</returns>
    public (string Value, DateTimeOffset Expires) Issue(User user)
    {
        // JWT time claims have second precision. Use the same expiry for the cookie.
        var issued = DateTimeOffset.FromUnixTimeSeconds(clock.GetUtcNow().ToUnixTimeSeconds());
        var expires = issued.AddHours(1);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = issued.UtcDateTime,
            NotBefore = issued.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(key, Algorithm),
            Claims = new Dictionary<string, object>
            {
                [SubjectClaim] = user.Id.ToString(CultureInfo.InvariantCulture),
                [RoleClaim] = user.Role.ToString()
            }
        });
        return (token, expires);
    }
}
