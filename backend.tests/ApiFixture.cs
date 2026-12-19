using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Leave.Api.Tests;

public class ApiFixture : IAsyncLifetime
{
    protected virtual void ConfigureAllocations(IServiceCollection services) { }

    public const string DemoPassword = "Synthetic-Integration-Test-Password!";
    private readonly string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    public TestClock Clock { get; } = new();
    internal TestLogProvider Logs { get; } = new();

    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:18.7-bookworm")
        .WithDatabase("leave_integration")
        .WithPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(20)))
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    internal string ConnectionString => database.GetConnectionString();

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
                    ["Authentication:SigningKey"] = signingKey,
                    ["Authentication:AllowLocalHttp"] = "true"
                }))
                .ConfigureLogging(logging => logging.AddProvider(Logs))
                .ConfigureServices(services =>
                {
                    ConfigureAllocations(services);
                    services.AddSingleton<TimeProvider>(Clock);
                    services.AddSingleton<ProbeState>();
                    services.AddControllers().AddApplicationPart(typeof(RoleProbeController).Assembly);
                }));
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
        await database.DisposeAsync();
    }
}

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset? Now { get; set; }
    public override DateTimeOffset GetUtcNow() => Now ?? DateTimeOffset.UtcNow;
}
