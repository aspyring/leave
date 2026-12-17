using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Leave.Api.Tests;

public sealed class BrowserSecurityTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Theory]
    [InlineData("http://localhost:3000", true)]
    [InlineData("http://localhost:3001", false)]
    [InlineData("https://localhost:3000", false)]
    [InlineData("http://127.0.0.1:3000", false)]
    public async Task PreflightOnlyGrantsCredentialsToExactOrigin(string origin, bool allowed)
    {
        using var client = fixture.Factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-protection");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
            Assert.Contains("POST", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Methods")).Split(','));
            Assert.Contains("X-CSRF-Protection", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")));
        }
        else
        {
            Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        }
    }

    [Theory]
    [InlineData(null, "1")]
    [InlineData("null", "1")]
    [InlineData("http://localhost:3001", "1")]
    [InlineData("http://localhost:3000, http://localhost:3000", "1")]
    [InlineData("http://localhost:3000", null)]
    [InlineData("http://localhost:3000", "2")]
    [InlineData("http://localhost:3000", "1, 1")]
    public async Task RejectsIncompleteCsrfWithoutChangingSession(string? origin, string? csrf)
    {
        using var client = fixture.Factory.CreateClient();
        using var failedLogin = await AuthTests.SendPostAsync(client, "/api/auth/login",
            JsonContent.Create(new { email = "manager@example.test", password = ApiFixture.DemoPassword }), origin, csrf);
        Assert.Equal(HttpStatusCode.Forbidden, failedLogin.StatusCode);
        Assert.False(failedLogin.Headers.Contains("Set-Cookie"));
        using var anonymous = await AuthTests.SendPostAsync(client, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var login = await AuthTests.LoginAsync(client, "manager@example.test", ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        using var failedLogout = await AuthTests.SendPostAsync(client, "/api/auth/logout", origin: origin, csrf: csrf);
        Assert.Equal(HttpStatusCode.Forbidden, failedLogout.StatusCode);
        Assert.False(failedLogout.Headers.Contains("Set-Cookie"));
        using var me = await client.GetAsync("/api/auth/me");
        me.EnsureSuccessStatusCode();
        var state = fixture.Factory.Services.GetRequiredService<ProbeState>();
        var before = state.MutationCount;
        using var rejected = await AuthTests.SendPostAsync(client, "/api/test-only/manager", origin: origin, csrf: csrf);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        Assert.Equal(before, state.MutationCount);
        using var accepted = await AuthTests.SendPostAsync(client, "/api/test-only/manager");
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        Assert.Equal(before + 1, state.MutationCount);
    }
}
