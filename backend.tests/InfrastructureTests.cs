using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leave.Api.Tests;

/// <summary>Checks anonymous health probes and repeated database setup against the container.</summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class InfrastructureTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>Requires a successful health payload without signing in.</summary>
    /// <param name="path">The API route under test.</param>
    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/health/database")]
    public async Task HealthEndpointsRemainPublic(string path)
    {
        using var client = fixture.Factory.CreateClient();
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        Assert.Contains("\"status\":\"ok\"", await response.Content.ReadAsStringAsync());
    }

    /// <summary>Checks that migration leaves no pending schema steps and seed counts remain stable.</summary>
    [Fact]
    public async Task MigrationsAndSeedAreRepeatable()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await database.Database.GetPendingMigrationsAsync());
        database.Database.Migrate();
        Assert.Equal(2, await database.Users.CountAsync(u => u.Role == UserRole.Employee));
        Assert.Equal(1, await database.Users.CountAsync(u => u.Role == UserRole.Manager));
        Assert.Equal(2, await database.LeaveTypes.CountAsync());
    }
}
