using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leave.Api.Tests;

public sealed class InfrastructureTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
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
