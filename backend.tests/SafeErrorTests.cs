using System.Net;
using System.Text;
using System.Text.Json;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;

namespace Leave.Api.Tests;

/// <summary>Tests the public and diagnostic sides of failure handling together.</summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class SafeErrorTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>
    /// Looks for matching trace identifiers and useful event categories while excluding synthetic secrets, raw
    /// input and exception markers from responses and logs.
    /// </summary>
    [Fact]
    public async Task FailuresAndLogsDoNotDiscloseCredentialMaterial()
    {
        using var client = fixture.Factory.CreateClient();
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hash = await database.Users.Where(u => u.Email == "employee1@example.test")
            .Select(u => u.PasswordHash).SingleAsync();
        const string rawMarker = "private-login-body-marker";
        const string invalidTokenMarker = "private-rejected-cookie-marker";
        using var login = await AuthTests.LoginAsync(client, "employee1@example.test", ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        var jwt = SetCookieHeaderValue.Parse(AuthTests.AssertCookie(login, secure: false)).Value.Value!;
        using var malformed = new StringContent($"{{\"email\":{{\"unknown\":\"{rawMarker}\"}}}}", Encoding.UTF8, "application/json");
        using var invalid = await AuthTests.SendPostAsync(client, "/api/auth/login", malformed);
        using var denied = await client.GetAsync("/api/test-only/manager");
        using var error = await client.GetAsync("/api/test-only/error");
        using var failedLogin = await AuthTests.LoginAsync(client, "missing@example.test", rawMarker);
        using var anonymous = fixture.Factory.CreateClient();
        using var invalidCookie = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        invalidCookie.Headers.Add("Cookie", $"leave_auth={invalidTokenMarker}");
        using var challenge = await anonymous.SendAsync(invalidCookie);
        Assert.DoesNotContain("error_description", challenge.Headers.WwwAuthenticate.ToString());
        var key = Convert.ToBase64String(fixture.Factory.Services.GetRequiredService<SymmetricSecurityKey>().Key);
        var dbPassword = fixture.Factory.Services.GetRequiredService<IConfiguration>()["Database:Password"]!;
        string[] secrets = [ApiFixture.DemoPassword, hash, jwt, key, dbPassword, ProbeState.ExceptionMarker, rawMarker, invalidTokenMarker];
        foreach (var (response, status) in new[]
        {
            (invalid, HttpStatusCode.BadRequest), (denied, HttpStatusCode.Forbidden),
            (error, HttpStatusCode.InternalServerError), (failedLogin, HttpStatusCode.Unauthorized),
            (challenge, HttpStatusCode.Unauthorized)
        })
        {
            Assert.Equal(status, response.StatusCode);
            Assert.True(response.Content.Headers.ContentType?.MediaType == "application/problem+json",
                $"Expected ProblemDetails for {status}; got {response.Content.Headers.ContentType}.");
            Assert.True(response.Headers.CacheControl?.NoStore);
            var body = await response.Content.ReadAsStringAsync();
            using var problem = JsonDocument.Parse(body);
            var trace = problem.RootElement.GetProperty("traceId").GetString();
            Assert.False(string.IsNullOrWhiteSpace(trace));
            if (status == HttpStatusCode.InternalServerError)
            {
                Assert.Contains(fixture.Logs.Messages, line => line.Contains(trace!, StringComparison.Ordinal));
            }
            foreach (var secret in secrets)
            {
                Assert.DoesNotContain(secret, body, StringComparison.Ordinal);
            }
        }
        var logs = string.Join('\n', fixture.Logs.Messages);
        Assert.Contains("Sign-in rejected", logs);
        Assert.Contains("Role authorization rejected", logs);
        Assert.Contains("Unexpected API error", logs);
        foreach (var secret in secrets)
        {
            Assert.DoesNotContain(secret, logs, StringComparison.Ordinal);
        }
    }
}
