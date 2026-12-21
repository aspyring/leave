using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Exercises the period contract through authenticated HTTP and independent PostgreSQL reads.</summary>
public sealed class HalfDayTests : ApiFixture
{
    /// <summary>Explicit invalid periods cannot silently become whole days or leak into errors or logs.</summary>
    [Fact]
    public async Task InvalidPeriodsAndNonWorkingDatesDoNotReserveLeave()
    {
        Clock.Now = Now;
        using var employee = await SignInAsync(this, "employee1");
        foreach (var dayPart in new object?[] { null, "", " ", "morning", "1", 1, false, "Morning, Afternoon", "private-overpost-marker" })
        {
            using var response = await SubmitAsync(employee, new
            {
                leaveTypeCode = "Annual", startDate = "2027-03-11", endDate = "2027-03-11", dayPart
            });
            await AssertProblemAsync(response, HttpStatusCode.BadRequest);
            Assert.DoesNotContain("private-overpost-marker", await response.Content.ReadAsStringAsync());
        }
        Assert.DoesNotContain(Logs.Messages, message => message.Contains("private-overpost-marker"));
        foreach (var dayPart in new[] { "Morning", "Afternoon" })
        {
            // Include provisional Eid, a Friday holiday, a weekend festival and its separate Monday holiday.
            foreach (var date in new[] { "2027-03-10", "2027-03-12", "2027-03-13", "2027-09-05", "2027-09-06", "2028-01-03" })
            {
                using var result = await SubmitAsync(employee, new { leaveTypeCode = "Sick", startDate = date, endDate = date, dayPart });
                await AssertProblemAsync(result, HttpStatusCode.BadRequest);
            }
            using var range = await SubmitAsync(employee, new
            {
                leaveTypeCode = "Annual", startDate = "2027-03-11", endDate = "2027-03-12", dayPart
            });
            await AssertProblemAsync(range, HttpStatusCode.BadRequest);
        }
        Assert.Empty(await ReadDatabaseAsync(this));
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>Tests the translated overlap predicate across categories for every pair of active periods.</summary>
    /// <param name="approve">Whether to retain each first charge through manager approval before competing.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActivePeriodsAcrossTypes(bool approve)
    {
        Clock.Now = Now;
        using var employee = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        var date = new DateOnly(2027, 6, 1);
        foreach (var existing in Enum.GetNames<LeaveDayPart>())
        foreach (var proposed in Enum.GetNames<LeaveDayPart>())
        {
            using var first = await SubmitAsync(employee, new { leaveTypeCode = "Annual", startDate = date, endDate = date, dayPart = existing });
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            var saved = (await first.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
            Assert.Equal(existing, saved.DayPart);
            Assert.Equal(existing == "FullDay" ? 1m : 0.5m, saved.DaysTaken);
            var pending = await manager.GetFromJsonAsync<ManagerLeaveRequestResponse>($"{Requests}/{saved.Id}");
            Assert.Equal((existing, saved.DaysTaken), (pending!.DayPart, pending.DaysTaken));
            if (approve)
            {
                using var decision = await DecideAsync(manager, saved.Id, "approve", new { reviewedVersion = 1 });
                decision.EnsureSuccessStatusCode();
            }
            using var second = await SubmitAsync(employee, new { leaveTypeCode = "Sick", startDate = date, endDate = date, dayPart = proposed });
            var allowed = (existing, proposed) is ("Morning", "Afternoon") or ("Afternoon", "Morning");
            Assert.Equal(allowed ? HttpStatusCode.Created : HttpStatusCode.Conflict, second.StatusCode);
            do { date = date.AddDays(1); } while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        }
        Assert.Equal(11, (await ReadDatabaseAsync(this)).Length);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>Cancellation and rejection release just their half; approval retains it across rereads.</summary>
    [Fact]
    public async Task TerminalTransitionsApplyTheStoredHalfOnce()
    {
        Clock.Now = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        using var employee = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        foreach (var date in new[] { "2026-12-01", "2027-03-11" })
        foreach (var type in new[] { "Annual", "Sick" })
        foreach (var action in new[] { "cancel", "reject", "approve" })
        {
            var dayPart = type == "Annual" ? "Morning" : "Afternoon";
            using var create = await SubmitAsync(employee, new { leaveTypeCode = type, startDate = date, endDate = date, dayPart });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var row = (await create.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
            Assert.Equal(0.5m, row.DaysTaken);
            await BalanceAssertions.CheckAsync(this);
            Task<HttpResponseMessage> Transition() => action switch
            {
                "cancel" => CancelAsync(employee, row.Id, 1),
                "reject" => DecideAsync(manager, row.Id, action, new { reviewedVersion = 1, reason = "Cover" }),
                _ => DecideAsync(manager, row.Id, action, new { reviewedVersion = 1 })
            };
            using var success = await Transition();
            success.EnsureSuccessStatusCode();
            using var repeat = await Transition();
            await AssertProblemAsync(repeat, HttpStatusCode.Conflict);
            var detail = await employee.GetFromJsonAsync<LeaveRequestResponse>($"{Route}/{row.Id}");
            var stored = await ReadRequestAsync(this, row.Id);
            Assert.Equal((dayPart, 0.5m, 2), (detail!.DayPart, detail.DaysTaken, detail.Version));
            Assert.Equal((dayPart, 0.5m, detail.Status), (stored.DayPart.ToString(), stored.DaysTaken, stored.Status.ToString()));
            await BalanceAssertions.CheckAsync(this);
        }
    }
}
