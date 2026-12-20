using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Auth;
using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Leave.Api.Tests;

/// <summary>
/// Checks the complete browser session contract against seeded accounts and test-only role probes.
/// </summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class AuthTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>Checks normalised identity, private responses, cookie scope and loss of access after logout.</summary>
    /// <param name="email">The synthetic sign-in address.</param>
    /// <param name="role">The seeded role expected in the profile.</param>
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

    /// <summary>
    /// Requires identical failures without a cookie for unknown accounts and incorrect passwords, including
    /// extra whitespace.
    /// </summary>
    /// <param name="email">The synthetic sign-in address.</param>
    /// <param name="password">The password supplied for this attempt.</param>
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

    /// <summary>Distinguishes an anonymous challenge from a role denial and verifies the fallback policy.</summary>
    /// <param name="email">The synthetic sign-in address.</param>
    /// <param name="allowed">The probe matching the account role.</param>
    /// <param name="forbidden">The opposite role probe.</param>
    [Theory]
    [InlineData("employee1@example.test", "employee", "manager")]
    [InlineData("manager@example.test", "manager", "employee")]
    public async Task RolePoliciesDistinguishAnonymousAndWrongRole(string email, string allowed, string forbidden)
    {
        using var client = fixture.Factory.CreateClient();
        using var anonymous = await client.GetAsync($"/api/test-only/{allowed}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var fallback = await client.GetAsync("/api/test-only/fallback");
        Assert.Equal(HttpStatusCode.Unauthorized, fallback.StatusCode);
        using var login = await LoginAsync(client, email, ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        using var accepted = await client.GetAsync($"/api/test-only/{allowed}");
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        using var denied = await client.GetAsync($"/api/test-only/{forbidden}");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    /// <summary>
    /// Verifies a successful legacy login replaces the stored hash and preserves significant whitespace.
    /// </summary>
    [Fact]
    public async Task LoginUpgradesLegacyHashAndPreservesPasswordWhitespace()
    {
        const string password = "  Test-only legacy password  ";
        using var client = fixture.Factory.CreateClient();
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = new User { Email = "legacy@example.test", DisplayName = "Legacy Test", PasswordHash = "" };
        var legacy = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2
        }));
        account.PasswordHash = legacy.HashPassword(account, password);
        database.Users.Add(account);
        await database.SaveChangesAsync();

        using var response = await LoginAsync(client, account.Email, password);
        response.EnsureSuccessStatusCode();
        var updated = await database.Users.AsNoTracking().SingleAsync(u => u.Id == account.Id);
        Assert.NotEqual(account.PasswordHash, updated.PasswordHash);
        Assert.NotEqual(password, updated.PasswordHash);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(updated, updated.PasswordHash, password));
    }

    /// <summary>
    /// Shows that profile restoration rechecks the database but a previously issued role claim still passes a
    /// claim-only policy.
    /// </summary>
    [Fact]
    public async Task CurrentUserRejectsChangedRoleWithoutClaimingGlobalRevocation()
    {
        using var client = fixture.Factory.CreateClient();
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = new User { Email = "role-change@example.test", DisplayName = "Role Test", PasswordHash = "" };
        account.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>()
            .HashPassword(account, ApiFixture.DemoPassword);
        database.Users.Add(account);
        await database.SaveChangesAsync();
        using var login = await LoginAsync(client, account.Email, ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();

        account.Role = UserRole.Manager;
        await database.SaveChangesAsync();
        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        using var oldPolicy = await client.GetAsync("/api/test-only/employee");
        Assert.Equal(HttpStatusCode.NoContent, oldPolicy.StatusCode);
    }

    /// <summary>
    /// Builds a browser-like POST, allowing individual security headers to be omitted for negative cases.
    /// </summary>
    /// <param name="client">The client carrying the session under test.</param>
    /// <param name="path">The API route under test.</param>
    /// <param name="content">The optional request payload.</param>
    /// <param name="origin">The simulated browser origin, omitted when null.</param>
    /// <param name="csrf">The custom header value, omitted when null.</param>
    /// <returns>The response for the caller to inspect and dispose.</returns>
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

    /// <summary>Exercises the real login action using the standard browser headers.</summary>
    /// <param name="client">The client carrying the session under test.</param>
    /// <param name="email">The synthetic sign-in address.</param>
    /// <param name="password">The password supplied for this attempt.</param>
    /// <returns>The unmodified login response, including any cookie.</returns>
    internal static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        SendPostAsync(client, "/api/auth/login", JsonContent.Create(new { email, password }));

    /// <summary>Checks host-only scope, script protection, same-site policy, path and transport flags.</summary>
    /// <param name="response">The response whose contract is being checked.</param>
    /// <param name="secure">Whether the transport requires a Secure cookie.</param>
    /// <returns>The single Set-Cookie value for further assertions.</returns>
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
