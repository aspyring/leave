using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Provides a persisted-state check independent of the balance service.</summary>
internal static class BalanceAssertions
{
    // Deliberately use a fresh scope and an in-memory sum independent of the production query.
    /// <summary>
    /// Checks eight balances for two employees, two categories and two years against saved active durations.
    /// Call only after competing writes have finished.
    /// </summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    /// <returns>A task covering fresh reads and all allowance assertions.</returns>
    internal static async Task CheckAsync(ApiFixture fixture)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.LeaveBalances.AsNoTracking().ToListAsync();
        var requests = await ReadDatabaseAsync(fixture);
        Assert.Equal(8, rows.Count);
        foreach (var b in rows)
        {
            var used = requests.Where(r => r.EmployeeId == b.EmployeeId && r.LeaveTypeCode == b.LeaveTypeCode &&
                r.StartDate.Year == b.CalendarYear && r.Status is LeaveStatus.Pending or LeaveStatus.Approved)
                .Sum(r => r.DaysTaken);
            Assert.Equal(b.LeaveTypeCode == "Annual" ? 22 : 15, b.AllocatedDays);
            Assert.Equal(b.AllocatedDays - used, b.RemainingDays);
        }
    }
}

/// <summary>
/// Verifies reservation, release and isolation of yearly entitlements across the request lifecycle.
/// </summary>
public sealed class LeaveBalanceLifecycleTests : ApiFixture
{
    /// <summary>
    /// Spends the full allowance, refuses an extra day and checks stale, successful and repeated transitions.
    /// Approval runs last because it retains the charge.
    /// </summary>
    /// <param name="type">The allocation code, Annual or Sick.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <param name="days">The independently expected working-day charge.</param>
    [Theory]
    [InlineData("Annual", "2027-02-04", 22)]
    [InlineData("Sick", "2027-01-25", 15)]
    public async Task ExactBalanceAndTerminalTransitions(string type, string end, int days)
    {
        Clock.Now = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        using var employee = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        var input = Submission("2027-01-04", end, type);
        foreach (var action in new[] { "cancel", "reject", "approve" })
        {
            using var created = await SubmitAsync(employee, input);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var saved = (await created.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
            Assert.Equal(days, saved.DaysTaken);
            await BalanceAssertions.CheckAsync(this);
            using var excess = await SubmitAsync(employee, Submission("2027-03-01", "2027-03-01", type));
            await AssertProblemAsync(excess, HttpStatusCode.BadRequest);
            Assert.Contains("Requested: 1 day. Available: 0 days.", await excess.Content.ReadAsStringAsync());
            // Keep the action fixed and vary only the revision to distinguish stale, accepted and repeated attempts.
            Task<HttpResponseMessage> Transition(int version) => action switch
            {
                "cancel" => CancelAsync(employee, saved.Id, version),
                "approve" => DecideAsync(manager, saved.Id, action, new { reviewedVersion = version }),
                _ => DecideAsync(manager, saved.Id, action, new { reviewedVersion = version, reason = "Coverage" })
            };
            using var stale = await Transition(2);
            await AssertProblemAsync(stale, HttpStatusCode.Conflict);
            await BalanceAssertions.CheckAsync(this);
            using var success = await Transition(1);
            Assert.Equal(HttpStatusCode.OK, success.StatusCode);
            using var repeated = await Transition(1);
            await AssertProblemAsync(repeated, HttpStatusCode.Conflict);
            await BalanceAssertions.CheckAsync(this);
        }
        using var otherYear = await SubmitAsync(employee, Submission("2026-12-01", "2026-12-01", type));
        using var otherType = await SubmitAsync(employee, Submission("2027-03-02", "2027-03-02",
            type == "Annual" ? "Sick" : "Annual"));
        Assert.Equal(HttpStatusCode.Created, otherYear.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherType.StatusCode);
        Assert.Equal(5, (await ReadDatabaseAsync(this)).Length);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>
    /// Keeps a future reservation while processing each earlier-year outcome, then starts a second host against
    /// the same database.
    /// </summary>
    /// <param name="type">The allocation code, Annual or Sick.</param>
    [Theory]
    [InlineData("Annual")]
    [InlineData("Sick")]
    public async Task EarlierYearTransitionsLeaveNextYearReservationIntact(string type)
    {
        Clock.Now = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        using var employee = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        using var future = await SubmitAsync(employee, Submission("2027-01-04", "2027-01-08", type));
        Assert.Equal(HttpStatusCode.Created, future.StatusCode);
        foreach (var action in new[] { "cancel", "reject", "approve" })
        {
            using var created = await SubmitAsync(employee, Submission("2026-12-07", "2026-12-09", type));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var saved = (await created.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
            await BalanceAssertions.CheckAsync(this);
            using var result = action switch
            {
                "cancel" => await CancelAsync(employee, saved.Id, saved.Version),
                "reject" => await DecideAsync(manager, saved.Id, action, new { reviewedVersion = saved.Version, reason = "Coverage" }),
                _ => await DecideAsync(manager, saved.Id, action, new { reviewedVersion = saved.Version })
            };
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            await BalanceAssertions.CheckAsync(this);
        }
        await using var restart = Factory.WithWebHostBuilder(_ => { });
        using var client = restart.CreateClient();
        await BalanceAssertions.CheckAsync(this);
        var history = await ReadDatabaseAsync(this);
        Assert.Equal(4, history.Length);
        Assert.Equal(LeaveStatus.Pending, history.Single(r => r.StartDate.Year == 2027).Status);
    }

    /// <summary>Confirms that a finite date alone cannot extend the ordinary two-year policy.</summary>
    /// <param name="date">A finite weekday outside the configured allocation years.</param>
    [Theory]
    [InlineData("2028-01-03")]
    [InlineData("9999-12-30")]
    public async Task OrdinaryHostDoesNotInventFutureAllocations(string date)
    {
        Clock.Now = Now;
        using var employee = await SignInAsync(this, "employee1");
        using var response = await SubmitAsync(employee, Submission(date, date));
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("2026 and 2027", await response.Content.ReadAsStringAsync());
        Assert.Empty(await ReadDatabaseAsync(this));
        await BalanceAssertions.CheckAsync(this);
    }
}
