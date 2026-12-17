using System.Globalization;
using Leave.Api.Data;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Leave.Api.Auth;

internal sealed class JwtTokenService(SymmetricSecurityKey key, TimeProvider clock)
{
    internal const string CookieName = "leave_auth";
    internal const string Issuer = "leave-api";
    internal const string Audience = "leave-api";
    internal const string SubjectClaim = "sub";
    internal const string RoleClaim = "role";
    internal const string Algorithm = SecurityAlgorithms.HmacSha256;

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
