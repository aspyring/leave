using System.Net;
using System.Net.Http.Json;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Exercises calendar and overlap rules under a controlled clock, including historical years.</summary>
public sealed class PublicHolidaySubmissionTests : ApiFixture
{
    /// <summary>Checks the amended date, additional Mondays, provisional Eid and a holiday-only range.</summary>
    [Fact]
    public async Task AppliesPublishedDatesAndPreservesCalendarOverlap()
    {
        Clock.Now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var employee = await SignInAsync(this, "employee1");
        foreach (var (start, end, days) in new[]
        {
            ("2026-09-15", "2026-09-15", 0),
            ("2026-09-15", "2026-09-16", 1),
            ("2026-11-06", "2026-11-10", 2),
            ("2027-03-10", "2027-03-10", 0),
            ("2027-03-11", "2027-03-12", 1),
            ("2027-09-05", "2027-09-07", 1),
            ("2027-10-29", "2027-11-02", 0),
            ("2027-10-28", "2027-11-03", 2)
        })
        {
            using var result = await SubmitAsync(employee, Submission(start, end));
            if (days == 0)
            {
                await AssertProblemAsync(result, HttpStatusCode.BadRequest);
                Assert.Contains("at least one working day", await result.Content.ReadAsStringAsync());
                continue;
            }
            Assert.Equal(HttpStatusCode.Created, result.StatusCode);
            Assert.Equal(days, (await result.Content.ReadFromJsonAsync<LeaveRequestResponse>())!.DaysTaken);
        }
        // Only Independence Day is shared, but both inclusive periods occupy that date.
        using var overlap = await SubmitAsync(employee, Submission("2027-03-12", "2027-03-15", "Sick"));
        await AssertProblemAsync(overlap, HttpStatusCode.Conflict);
        Assert.Equal(new decimal[] { 1, 2, 1, 1, 2 }, (await ReadDatabaseAsync(this)).Select(r => r.DaysTaken));
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>Unsupported coverage takes precedence over a weekend-only error, but not invalid bounds.</summary>
    [Fact]
    public async Task UnsupportedYearsAreNotEmptyCalendars()
    {
        Clock.Now = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var employee = await SignInAsync(this, "employee1");
        foreach (var date in new[] { "2025-01-04", "2028-01-01" })
        {
            using var result = await SubmitAsync(employee, Submission(date, date));
            await AssertProblemAsync(result, HttpStatusCode.BadRequest);
            Assert.Contains("2026 and 2027", await result.Content.ReadAsStringAsync());
        }
        using var cross = await SubmitAsync(employee, Submission("2025-12-31", "2026-01-01"));
        await AssertProblemAsync(cross, HttpStatusCode.BadRequest);
        Assert.Contains("same calendar year", await cross.Content.ReadAsStringAsync());
        Assert.Empty(await ReadDatabaseAsync(this));
        await BalanceAssertions.CheckAsync(this);
    }
}
