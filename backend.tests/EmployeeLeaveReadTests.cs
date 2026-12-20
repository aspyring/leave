using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Checks the privacy boundary of personal history with separate employee identities.</summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class EmployeeLeaveReadTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>
    /// Compares list and detail projections, including private rejection text, and requires identical status
    /// codes for foreign and missing keys.
    /// </summary>
    [Fact]
    public async Task CollectionAndDetailExposeOnlyOwnedRequests()
    {
        using var first = await SignInAsync(fixture, "employee1");
        using var second = await SignInAsync(fixture, "employee2");
        var owned = await first.GetFromJsonAsync<LeaveRequestResponse[]>(Route);
        Assert.Empty(owned!);

        var date = new DateOnly(2027, 2, 5);
        var pending = await SeedAsync(fixture, date, date);
        var rejected = await SeedAsync(fixture, date, date, LeaveStatus.Rejected);
        var foreign = await SeedAsync(fixture, date, date, account: "employee2");

        owned = await first.GetFromJsonAsync<LeaveRequestResponse[]>(Route);
        Assert.Equal(new[] { rejected, pending }, owned!.Select(request => request.Id));
        Assert.Equal(foreign, Assert.Single((await second.GetFromJsonAsync<LeaveRequestResponse[]>(Route))!).Id);
        var detail = await first.GetFromJsonAsync<LeaveRequestResponse>($"{Route}/{rejected}");
        Assert.Equal(owned![0], detail);
        Assert.Equal("Rejected", detail!.Status);
        Assert.Equal("Synthetic test outcome", detail.RejectionReason);
        Assert.NotNull(detail.DecidedById);

        using var hidden = await first.GetAsync($"{Route}/{foreign}");
        using var missing = await first.GetAsync($"{Route}/{long.MaxValue}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(hidden.StatusCode, missing.StatusCode);
        Assert.Equal("application/problem+json", hidden.Content.Headers.ContentType?.MediaType);
        Assert.True(hidden.Headers.CacheControl?.NoStore);
        Assert.Equal(3, (await ReadDatabaseAsync(fixture)).Length);
    }

    /// <summary>Requires an employee on both collection and detail routes.</summary>
    /// <param name="suffix">An empty suffix selects the collection; a key selects detail.</param>
    [Theory]
    [InlineData("")]
    [InlineData("/1")]
    public async Task ReadEndpointsRequireEmployeePolicy(string suffix)
    {
        using var anonymous = fixture.Factory.CreateClient();
        using var manager = await SignInAsync(fixture, "manager");
        using var unauthorized = await anonymous.GetAsync(Route + suffix);
        using var forbidden = await manager.GetAsync(Route + suffix);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
