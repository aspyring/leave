using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Checks the shared decision timeline independently of the pending queue fixture.</summary>
/// <param name="fixture">An isolated host with a controllable clock and real PostgreSQL.</param>
public sealed class ManagerHistoryTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>Distinguishes decision order from creation order and preserves historical charges.</summary>
    [Fact]
    public async Task HistoryReturnsOnlyDecisionsInStableOrderWithoutRepricing()
    {
        fixture.Clock.Now = Now;
        using var manager = await SignInAsync(fixture, "manager");
        using var employee = await SignInAsync(fixture, "employee1");
        const string path = Requests + "/history";
        var date = new DateOnly(2027, 3, 1);
        await SeedAsync(fixture, date, date);
        await SeedAsync(fixture, date, date, LeaveStatus.Cancelled);
        Assert.Empty((await manager.GetFromJsonAsync<ManagerDecisionResponse[]>(path))!);

        using var submission = await SubmitAsync(employee, new
        {
            leaveTypeCode = "Annual", startDate = "2027-03-09", endDate = "2027-03-09", dayPart = "Morning"
        });
        var half = (await submission.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        // Seed a one-day legacy charge spanning several weekdays and two decisions at the same instant.
        var approved = await SeedAsync(fixture, date, date.AddDays(3), LeaveStatus.Approved, "employee2");
        var rejected = await SeedAsync(fixture, date, date, LeaveStatus.Rejected);
        fixture.Clock.Now = Now.AddMinutes(1);
        using var second = await SignInSecondManagerAsync(fixture);
        using var decision = await DecideAsync(second, half.Id, "reject",
            new { reviewedVersion = half.Version, reason = "Cover needed" });
        decision.EnsureSuccessStatusCode();
        var before = await ReadDatabaseAsync(fixture);
        using var response = await manager.GetAsync(path);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var rows = (await response.Content.ReadFromJsonAsync<ManagerDecisionResponse[]>())!;
        Assert.Equal(new[] { half.Id, rejected, approved }, rows.Select(row => row.Request.Id));
        Assert.Equal(await decision.Content.ReadFromJsonAsync<LeaveRequestResponse>(), rows[0].Request);
        Assert.Equal("Second reviewer", rows[0].ManagerDisplayName);
        Assert.NotEqual(rows[2].Request.DecidedById, rows[0].Request.DecidedById);
        var otherView = await second.GetFromJsonAsync<ManagerDecisionResponse[]>(path);
        Assert.Equal(rows, otherView);
        Assert.Equal("Morning", rows[0].Request.DayPart);
        Assert.Equal(0.5m, rows[0].Request.DaysTaken);
        Assert.Equal("Cover needed", rows[0].Request.RejectionReason);
        Assert.Equal("Demo Employee 2", rows[2].EmployeeDisplayName);
        Assert.Equal("Approved", rows[2].Request.Status);
        Assert.Null(rows[2].Request.RejectionReason);
        Assert.Equal(1m, rows[2].Request.DaysTaken);
        Assert.Equivalent(before, await ReadDatabaseAsync(fixture), strict: true);
    }
}
