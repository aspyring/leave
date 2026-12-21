using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Leave.Api.Tests;

/// <summary>
/// Hosts the real API against disposable PostgreSQL. As a class fixture it shares state within a suite.
/// Tests inheriting it directly get a fresh instance per case.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    /// <summary>Allows specialised fixtures to substitute allocations or a controlled notification transport.</summary>
    /// <param name="services">The test host registrations.</param>
    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    /// <summary>The synthetic credential shared by the seed and test clients only.</summary>
    public const string DemoPassword = "Synthetic-Integration-Test-Password!";
    /// <summary>A fresh signing key keeps tokens local to this fixture.</summary>
    private readonly string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    /// <summary>The time source shared by issuance, validation and leave operations.</summary>
    public TestClock Clock { get; } = new();
    /// <summary>Captured diagnostics for correlation and disclosure checks.</summary>
    internal TestLogProvider Logs { get; } = new();

    /// <summary>The private database container, independent of development volumes and credentials.</summary>
    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:18.7-bookworm")
        .WithDatabase("leave_integration")
        .WithPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(20)))
        .Build();

    /// <summary>The configured host factory. Client creation can trigger startup migrations.</summary>
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    /// <summary>The container connection used for independent SQL checks and legacy setup.</summary>
    internal string ConnectionString => database.GetConnectionString();

    /// <summary>
    /// Starts PostgreSQL before configuring the host with its assigned port, synthetic settings and test-only
    /// probes.
    /// </summary>
    /// <returns>A task completing when the factory is configured.</returns>
    public async Task InitializeAsync()
    {
        await database.StartAsync();
        var settings = new NpgsqlConnectionStringBuilder(database.GetConnectionString());
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseEnvironment("LocalAssessment").ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Host"] = settings.Host,
                    ["Database:Port"] = settings.Port.ToString(),
                    ["Database:Name"] = settings.Database,
                    ["Database:Username"] = settings.Username,
                    ["Database:Password"] = settings.Password,
                    ["Database:DemoPassword"] = DemoPassword,
                    // Never inherit SMTP delivery from the developer's environment.
                    ["DecisionEmail:Enabled"] = "false",
                    ["Authentication:SigningKey"] = signingKey,
                    ["Authentication:AllowLocalHttp"] = "true"
                }))
                .ConfigureLogging(logging => logging.AddProvider(Logs))
                .ConfigureServices(services =>
                {
                    ConfigureTestServices(services);
                    services.AddSingleton<TimeProvider>(Clock);
                    services.AddSingleton<ProbeState>();
                    services.AddControllers().AddApplicationPart(typeof(RoleProbeController).Assembly);
                }));
    }

    /// <summary>Disposes the host before removing its database, including when a test fails.</summary>
    /// <returns>A task covering asynchronous fixture cleanup.</returns>
    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
        await database.DisposeAsync();
    }
}

/// <summary>
/// Provides deterministic authentication and business-date boundaries without waiting for wall time.
/// </summary>
public sealed class TestClock : TimeProvider
{
    /// <summary>An optional instant override. Clear it after a case when sharing the fixture.</summary>
    public DateTimeOffset? Now { get; set; }
    /// <summary>Supplies the fixed instant when configured.</summary>
    /// <returns>The override or the real UTC time.</returns>
    public override DateTimeOffset GetUtcNow() => Now ?? DateTimeOffset.UtcNow;
}
