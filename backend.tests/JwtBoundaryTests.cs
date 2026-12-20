using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;

namespace Leave.Api.Tests;

/// <summary>Exercises token validation directly so browser cookie expiry cannot mask a server error.</summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class JwtBoundaryTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>Compares token and cookie expiry and probes the exact instant when acceptance must stop.</summary>
    [Fact]
    public async Task IssuedTokenExpiresAtExactlyOneHourWithoutClockSkew()
    {
        var issued = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        fixture.Clock.Now = issued;
        try
        {
            using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            using var login = await AuthTests.LoginAsync(client, "employee1@example.test", ApiFixture.DemoPassword);
            login.EnsureSuccessStatusCode();
            var cookie = SetCookieHeaderValue.Parse(AuthTests.AssertCookie(login, secure: false));
            var expires = issued.AddHours(1);
            var jwt = new JsonWebToken(cookie.Value.Value);
            Assert.Equal(issued.UtcDateTime, jwt.IssuedAt);
            Assert.Equal(expires.UtcDateTime, jwt.ValidTo);
            Assert.Equal(expires, cookie.Expires);

            fixture.Clock.Now = expires.AddTicks(-1);
            Assert.Equal(HttpStatusCode.OK, await CurrentUserWithCookieAsync(client, cookie.Value.Value!));
            fixture.Clock.Now = expires;
            Assert.Equal(HttpStatusCode.Unauthorized, await CurrentUserWithCookieAsync(client, cookie.Value.Value!));
            fixture.Clock.Now = expires.AddTicks(1);
            Assert.Equal(HttpStatusCode.Unauthorized, await CurrentUserWithCookieAsync(client, cookie.Value.Value!));
        }
        finally
        {
            fixture.Clock.Now = null;
        }
    }

    /// <summary>Proves a valid token works as a cookie but not as an alternative authorisation header.</summary>
    [Fact]
    public async Task AuthorizationHeaderCannotSubstituteForCookie()
    {
        using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var login = await AuthTests.LoginAsync(client, "manager@example.test", ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        var jwt = SetCookieHeaderValue.Parse(AuthTests.AssertCookie(login, secure: false)).Value.Value!;
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await CurrentUserWithCookieAsync(client, jwt));
    }

    /// <summary>
    /// Rejects malformed or untrusted credentials even when delivered through the correct cookie channel.
    /// </summary>
    /// <param name="fault">The token property deliberately made invalid.</param>
    [Theory]
    [InlineData("malformed")]
    [InlineData("wrong issuer")]
    [InlineData("wrong audience")]
    [InlineData("audience suffix")]
    [InlineData("wrong signature")]
    [InlineData("wrong algorithm")]
    [InlineData("missing role")]
    [InlineData("invalid subject")]
    [InlineData("future not-before")]
    [InlineData("no expiration")]
    public async Task RejectsInvalidCookieTokens(string fault)
    {
        using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var key = fault == "wrong signature" ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32))
            : fixture.Factory.Services.GetRequiredService<SymmetricSecurityKey>();
        var claims = new Dictionary<string, object> { ["sub"] = fault == "invalid subject" ? "0" : "1" };
        if (fault != "missing role")
        {
            claims["role"] = "Employee";
        }
        var now = DateTime.UtcNow;
        var algorithm = fault == "wrong algorithm" ? SecurityAlgorithms.HmacSha384 : SecurityAlgorithms.HmacSha256;
        var token = fault == "malformed" ? "not-a-jwt" : new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }
            .CreateToken(new SecurityTokenDescriptor
        {
            Issuer = fault == "wrong issuer" ? "other" : "leave-api",
            Audience = fault switch { "wrong audience" => "other", "audience suffix" => "leave-api/", _ => "leave-api" },
            NotBefore = fault == "future not-before" ? now.AddMinutes(1) : now,
            Expires = fault == "no expiration" ? null : now.AddHours(1),
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, algorithm)
        });
        Assert.Equal(HttpStatusCode.Unauthorized, await CurrentUserWithCookieAsync(client, token));
    }

    /// <summary>
    /// Documents the stateless session limit: deleting the browser cookie leaves a copied token valid until
    /// expiry.
    /// </summary>
    [Fact]
    public async Task LogoutClearsCookieButDoesNotRevokeACopiedToken()
    {
        using var client = fixture.Factory.CreateClient();
        using var login = await AuthTests.LoginAsync(client, "employee1@example.test", ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        var jwt = SetCookieHeaderValue.Parse(AuthTests.AssertCookie(login, secure: false)).Value.Value!;
        using var logout = await AuthTests.SendPostAsync(client, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var afterLogout = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
        using var withoutCookieJar = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        Assert.Equal(HttpStatusCode.OK, await CurrentUserWithCookieAsync(withoutCookieJar, jwt));
    }

    /// <summary>Presents an explicit cookie independently of automatic cookie expiry.</summary>
    /// <param name="client">The client carrying the session under test.</param>
    /// <param name="token">The synthetic credential under test.</param>
    /// <returns>The profile endpoint status for that credential.</returns>
    private static async Task<HttpStatusCode> CurrentUserWithCookieAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", $"leave_auth={token}");
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
