using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Leave.Api.Tests;

public sealed class ApiFixture : IAsyncLifetime
{
    public const string DemoPassword = "Synthetic-Integration-Test-Password!";
    private readonly string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:18.7-bookworm")
        .WithDatabase("leave_integration")
        .Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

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
                .ConfigureServices(services => services.AddControllers().AddApplicationPart(typeof(RoleProbeController).Assembly)));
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
