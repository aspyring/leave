using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Checks ownership and the irreversible Pending-to-Cancelled transition through the HTTP API.</summary>
public sealed class EmployeeCancellationTests : IClassFixture<ApiFixture>, IDisposable
{
    /// <summary>The class fixture that owns the isolated test host and clock.</summary>
    private readonly ApiFixture fixture;
    /// <summary>The synthetic request date reserved for these cases.</summary>
    private static readonly DateOnly Day = new(2027, 6, 1);

    /// <summary>Fixes the business date and token clock before creating authenticated clients.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    public EmployeeCancellationTests(ApiFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    /// <summary>Restores the shared clock so later cases do not inherit a simulated time.</summary>
    public void Dispose() => fixture.Clock.Now = null;

    /// <summary>
    /// Verifies history in a new session, absence from review, null decision fields and immediate reuse of the
    /// dates.
    /// </summary>
    [Fact]
    public async Task OwnerRetainsCancelledRecordAndCanReuseDates()
    {
        using var employee = await SignInAsync(fixture, "employee1");
        using var manager = await SignInAsync(fixture, "manager");
        var input = Submission("2027-06-02", "2027-06-03");
        using var submission = await SubmitAsync(employee, input);
        var created = (await submission.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        var id = created.Id;
        var review = await manager.GetFromJsonAsync<ManagerLeaveRequestResponse>($"{Requests}/{id}");
        fixture.Clock.Now = Now.AddMinutes(5);
        using var response = await CancelAsync(employee, id, created.Version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var expected = created with { Status = "Cancelled", Version = 2, UpdatedAt = Now.AddMinutes(5).UtcDateTime };
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<LeaveRequestResponse>());
        using var fresh = await SignInAsync(fixture, "employee1");
        Assert.Equal(expected, await fresh.GetFromJsonAsync<LeaveRequestResponse>($"{Route}/{id}"));
        Assert.Contains(expected, (await fresh.GetFromJsonAsync<LeaveRequestResponse[]>(Route))!);
        Assert.DoesNotContain((await manager.GetFromJsonAsync<ManagerLeaveRequestResponse[]>($"{Requests}/pending"))!,
            row => row.Id == id);
        using var detail = await manager.GetAsync($"{Requests}/{id}");
        await AssertProblemAsync(detail, HttpStatusCode.NotFound);
        using var repeat = await CancelAsync(employee, id, created.Version);
        using var approve = await DecideAsync(manager, id, "approve", new { reviewedVersion = review!.Version });
        using var reject = await DecideAsync(manager, id, "reject", new { reviewedVersion = review.Version, reason = "Cover" });
        foreach (var conflict in new[] { repeat, approve, reject })
        {
            await AssertProblemAsync(conflict, HttpStatusCode.Conflict);
        }
        using var replacement = await SubmitAsync(employee, input);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        var row = await ReadRequestAsync(fixture, id);
        Assert.Equal(LeaveStatus.Cancelled, row.Status);
        Assert.Equal(2, row.Version);
        Assert.Equal(created.CreatedAt, row.CreatedAt);
        Assert.Equal(expected.UpdatedAt, row.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, row.UpdatedAt.Kind);
        Assert.Null(row.DecidedAt);
        Assert.Null(row.DecidedById);
        Assert.Null(row.RejectionReason);
    }

    /// <summary>Ensures unauthorised or foreign requests cannot cancel leave or disclose ownership.</summary>
    [Fact]
    public async Task RequiresEmployeeSessionCsrfAndOwnership()
    {
        var id = await SeedAsync(fixture, Day, Day);
        var before = await ReadRequestAsync(fixture, id);
        using var anonymous = fixture.Factory.CreateClient();
        using var manager = await SignInAsync(fixture, "manager");
        using var employee = await SignInAsync(fixture, "employee1");
        using var other = await SignInAsync(fixture, "employee2");
        using var unauthorized = await CancelAsync(anonymous, id, 1);
        using var forbidden = await CancelAsync(manager, id, 1);
        using var foreign = await CancelAsync(other, id, 1);
        using var missing = await CancelAsync(employee, long.MaxValue, 1);
        using var noHeader = await AuthTests.SendPostAsync(employee, $"{Route}/{id}/cancel",
            JsonContent.Create(new { reviewedVersion = 1 }), csrf: null);
        using var wrongOrigin = await AuthTests.SendPostAsync(employee, $"{Route}/{id}/cancel",
            JsonContent.Create(new { reviewedVersion = 1 }), origin: "https://other.example.test");
        await AssertProblemAsync(unauthorized, HttpStatusCode.Unauthorized);
        await AssertProblemAsync(forbidden, HttpStatusCode.Forbidden);
        await AssertProblemAsync(noHeader, HttpStatusCode.Forbidden);
        await AssertProblemAsync(wrongOrigin, HttpStatusCode.Forbidden);
        await AssertProblemAsync(foreign, HttpStatusCode.NotFound);
        await AssertProblemAsync(missing, HttpStatusCode.NotFound);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }

    /// <summary>Rejects malformed revisions without changing the original row.</summary>
    [Fact]
    public async Task OnlyPositiveIntegerReviewedVersionAccepted()
    {
        var id = await SeedAsync(fixture, Day, Day);
        var before = await ReadRequestAsync(fixture, id);
        using var employee = await SignInAsync(fixture, "employee1");
        foreach (var body in new object[]
        {
            new { }, new { reviewedVersion = 0 }, new { reviewedVersion = "1" }, new { reviewedVersion = 1.5 },
            new { reviewedVersion = 1, employeeId = before.EmployeeId }, new { reviewedVersion = 1, status = "Cancelled" },
            new { reviewedVersion = 1, updatedAt = Now }
        })
        {
            using var response = await AuthTests.SendPostAsync(employee, $"{Route}/{id}/cancel", JsonContent.Create(body));
            await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        }
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }

    /// <summary>Requires both Pending state and the matching revision, not just one condition.</summary>
    /// <param name="status">The pre-existing lifecycle state.</param>
    /// <param name="version">The revision presented by the caller.</param>
    [Theory]
    [InlineData(LeaveStatus.Pending, 2)]
    [InlineData(LeaveStatus.Approved, 1)]
    [InlineData(LeaveStatus.Rejected, 1)]
    [InlineData(LeaveStatus.Cancelled, 1)]
    public async Task StaleOrTerminalRequestIsUnchanged(LeaveStatus status, int version)
    {
        using var employee = await SignInAsync(fixture, "employee1");
        var id = await SeedAsync(fixture, Day, Day, status);
        var before = await ReadRequestAsync(fixture, id);
        using var response = await CancelAsync(employee, id, version);
        await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }
}
