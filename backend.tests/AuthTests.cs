using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Auth;

namespace Leave.Api.Tests;

public sealed class AuthTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Theory]
    [InlineData("  EMPLOYEE1@example.test  ", "Employee")]
    [InlineData("employee2@example.test", "Employee")]
    [InlineData("manager@example.test", "Manager")]
    public async Task SeededUsersCanLoginReadIdentityAndLogout(string email, string role)
    {
        using var client = fixture.Factory.CreateClient();
        using var anonymous = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await LoginAsync(client, email, ApiFixture.DemoPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AssertCookie(login, secure: false);
        var expected = await login.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.Equal(role, expected?.Role);
        Assert.Equal(email.Trim().ToLowerInvariant(), expected?.Email);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.Equal(4, json.RootElement.EnumerateObject().Count());
        Assert.True(login.Headers.CacheControl?.NoStore);
        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(expected, await me.Content.ReadFromJsonAsync<CurrentUserResponse>());
        Assert.True(me.Headers.CacheControl?.NoStore);
        using var logout = await SendPostAsync(client, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", AssertCookie(logout, secure: false), StringComparison.OrdinalIgnoreCase);
        using var afterLogout = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Theory]
    [InlineData("employee1@example.test", "wrong")]
    [InlineData("missing@example.test", "wrong")]
    [InlineData("employee1@example.test", ApiFixture.DemoPassword + " ")]
    public async Task InvalidCredentialsReturnGenericFailureAndNoCookie(string email, string password)
    {
        using var client = fixture.Factory.CreateClient();
        using var response = await LoginAsync(client, email, password);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Invalid email or password.", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("employee1@example.test", "employee", "manager")]
    [InlineData("manager@example.test", "manager", "employee")]
    public async Task RolePoliciesDistinguishAnonymousAndWrongRole(string email, string allowed, string forbidden)
    {
        using var client = fixture.Factory.CreateClient();
        using var anonymous = await client.GetAsync($"/api/test-only/{allowed}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await LoginAsync(client, email, ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        using var accepted = await client.GetAsync($"/api/test-only/{allowed}");
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        using var denied = await client.GetAsync($"/api/test-only/{forbidden}");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    internal static async Task<HttpResponseMessage> SendPostAsync(HttpClient client, string path, HttpContent? content = null,
        string? origin = "http://localhost:3000", string? csrf = "1")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }
        if (csrf is not null)
        {
            request.Headers.TryAddWithoutValidation("X-CSRF-Protection", csrf);
        }
        return await client.SendAsync(request);
    }

    internal static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        SendPostAsync(client, "/api/auth/login", JsonContent.Create(new { email, password }));

    internal static string AssertCookie(HttpResponseMessage response, bool secure)
    {
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("leave_auth=", cookie);
        Assert.Contains("; httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; path=/api", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("; domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(secure, cookie.Contains("; secure", StringComparison.OrdinalIgnoreCase));
        return cookie;
    }
}
