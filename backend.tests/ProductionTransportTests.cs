using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leave.Api.Tests;

/// <summary>
/// Varies host configuration to check that assessment exceptions do not become production defaults.
/// </summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class ProductionTransportTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>Requires startup to fail for missing, malformed or undersized signing material.</summary>
    /// <param name="key">An intentionally unusable synthetic setting.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not a key")]
    [InlineData("YQ==")]
    public async Task InvalidSigningKeyPreventsStartup(string key)
    {
        await using var invalid = fixture.Factory.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Authentication:SigningKey"] = key })));
        var failure = Assert.Throws<InvalidOperationException>(() => invalid.CreateClient());
        Assert.Contains("Configure Authentication:SigningKey", failure.Message);
    }

    /// <summary>
    /// Checks that production skips demo accounts, rejects HTTP and uses Secure cookies over HTTPS despite
    /// local opt-in.
    /// </summary>
    [Fact]
    public async Task ProductionDisablesDemoSeedsAndHttpEvenWithLocalOptIn()
    {
        const string origin = "https://localhost:3000";
        await using var production = fixture.Factory.WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["FrontendOrigin"] = origin })));
        using var http = production.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var scope = production.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await database.Users.ToListAsync());
        var account = new User { Email = "tls@example.test", DisplayName = "TLS test", PasswordHash = "", Role = UserRole.Manager };
        account.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>()
            .HashPassword(account, ApiFixture.DemoPassword);
        database.Users.Add(account);
        await database.SaveChangesAsync();

        var credentials = new { email = account.Email, password = ApiFixture.DemoPassword };
        using var rejected = await AuthTests.SendPostAsync(http, "/api/auth/login", JsonContent.Create(credentials), origin);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.False(rejected.Headers.Contains("Set-Cookie"));

        using var https = production.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var login = await AuthTests.SendPostAsync(https, "/api/auth/login", JsonContent.Create(credentials), origin);
        login.EnsureSuccessStatusCode();
        AuthTests.AssertCookie(login, secure: true);
        using var me = await https.GetAsync("/api/auth/me");
        me.EnsureSuccessStatusCode();
        using var logout = await AuthTests.SendPostAsync(https, "/api/auth/logout", origin: origin);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        AuthTests.AssertCookie(logout, secure: true);
    }
}
