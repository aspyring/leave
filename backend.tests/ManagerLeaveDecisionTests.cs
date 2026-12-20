using System.Net;
using System.Net.Http.Json;
using Leave.Api.Auth;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>
/// Verifies decision metadata, visibility and terminal-state restrictions through real manager routes.
/// </summary>
public sealed class ManagerLeaveDecisionTests : IClassFixture<ApiFixture>, IDisposable
{
    /// <summary>The class fixture that owns the isolated test host and clock.</summary>
    private readonly ApiFixture fixture;
    /// <summary>The synthetic request date reserved for these cases.</summary>
    private static readonly DateOnly Date = new(2027, 4, 5);

    /// <summary>Fixes the business date and token clock before creating authenticated clients.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    public ManagerLeaveDecisionTests(ApiFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    /// <summary>Restores the shared clock so later cases do not inherit a simulated time.</summary>
    public void Dispose() => fixture.Clock.Now = null;

    /// <summary>
    /// Compares the receipt with persisted metadata and a fresh owner session, including UTC precision and
    /// removal from review.
    /// </summary>
    /// <param name="account">The synthetic account name without its email domain.</param>
    /// <param name="action">The manager action to exercise.</param>
    /// <param name="expected">The expected terminal status.</param>
    /// <param name="reason">The synthetic explanation or null when absent.</param>
    [Theory]
    [InlineData("employee1", "approve", LeaveStatus.Approved, null)]
    [InlineData("employee2", "reject", LeaveStatus.Rejected, "Équipe indisponible")]
    public async Task CommittedDecisionMatchesDatabaseAndNewOwnerSession(string account, string action,
        LeaveStatus expected, string? reason)
    {
        using var employee = await SignInAsync(fixture, account);
        using var submission = await SubmitAsync(employee, Submission("2027-04-12", "2027-04-13", "Sick"));
        Assert.Equal(HttpStatusCode.Created, submission.StatusCode);
        var created = (await submission.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        var original = await ReadRequestAsync(fixture, created.Id);
        using var logout = await AuthTests.SendPostAsync(employee, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var manager = await SignInAsync(fixture, "manager");
        var actor = (await manager.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!;
        var review = (await manager.GetFromJsonAsync<ManagerLeaveRequestResponse>($"{Requests}/{created.Id}"))!;
        var time = Now.AddMinutes(15);
        fixture.Clock.Now = time.AddTicks(7);
        object input = reason is null ? new { reviewedVersion = review.Version }
            : new { reviewedVersion = review.Version, reason = $"  {reason}\t" };
        using var response = await DecideAsync(manager, created.Id, action, input);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var outcome = (await response.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        Assert.Equal(created with
        {
            Status = expected.ToString(), Version = 2, UpdatedAt = time.UtcDateTime,
            DecidedAt = time.UtcDateTime, DecidedById = actor.Id, RejectionReason = reason
        }, outcome);
        Assert.Equal(DateTimeKind.Utc, outcome.DecidedAt!.Value.Kind);

        original.Status = expected;
        original.UpdatedAt = time.UtcDateTime;
        original.DecidedAt = time.UtcDateTime;
        original.DecidedById = actor.Id;
        original.RejectionReason = reason;
        original.Version++;
        Assert.Equivalent(original, await ReadRequestAsync(fixture, created.Id), strict: true);
        Assert.DoesNotContain((await manager.GetFromJsonAsync<ManagerLeaveRequestResponse[]>($"{Requests}/pending"))!,
            row => row.Id == created.Id);
        using var owner = await SignInAsync(fixture, account);
        Assert.Equal(outcome, await owner.GetFromJsonAsync<LeaveRequestResponse>($"{Route}/{created.Id}"));
        Assert.Contains(outcome, (await owner.GetFromJsonAsync<LeaveRequestResponse[]>(Route))!);
        using var other = await SignInAsync(fixture, account == "employee1" ? "employee2" : "employee1");
        using var hidden = await other.GetAsync($"{Route}/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    /// <summary>Rejects absent, blank or null-containing explanations without changing history.</summary>
    /// <param name="reason">The synthetic explanation or null when absent.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n\u2003")]
    [InlineData("test\0reason")]
    public async Task RejectionRequiresUsableReason(string? reason)
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        using var response = await DecideAsync(manager, id, "reject", new { reviewedVersion = 1, reason });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("reason", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }

    /// <summary>
    /// Distinguishes malformed input, stale versions and missing requests without persisting a decision.
    /// </summary>
    /// <param name="action">The manager action to exercise.</param>
    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task BothActionsRequirePositiveIntegerVersionAndExistingPendingRequest(string action)
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        var input = new Dictionary<string, object?>();
        if (action == "reject")
        {
            using var missingReason = await DecideAsync(manager, id, action, new { reviewedVersion = 1 });
            Assert.Equal(HttpStatusCode.BadRequest, missingReason.StatusCode);
            input["reason"] = "Test reason";
        }
        using var missingVersion = await DecideAsync(manager, id, action, input);
        Assert.Equal(HttpStatusCode.BadRequest, missingVersion.StatusCode);
        foreach (var invalid in new object?[] { null, 0, -1, "1", 1.5, long.MaxValue })
        {
            input["reviewedVersion"] = invalid;
            using var response = await DecideAsync(manager, id, action, input);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        input["reviewedVersion"] = 2;
        using var stale = await DecideAsync(manager, id, action, input);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var missing = await DecideAsync(manager, long.MaxValue, action, input);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }

    /// <summary>Checks that a matching version cannot reopen a completed or cancelled request.</summary>
    /// <param name="status">The pre-existing lifecycle state.</param>
    [Theory]
    [InlineData(LeaveStatus.Approved)]
    [InlineData(LeaveStatus.Rejected)]
    [InlineData(LeaveStatus.Cancelled)]
    public async Task EvenMatchingVersionsCannotChangeTerminalRequests(LeaveStatus status)
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date, status);
        var before = await ReadRequestAsync(fixture, id);
        using var approval = await DecideAsync(manager, id, "approve", new { reviewedVersion = before.Version });
        using var rejection = await DecideAsync(manager, id, "reject",
            new { reviewedVersion = before.Version, reason = "Should not overwrite" });
        Assert.Equal(HttpStatusCode.Conflict, approval.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rejection.StatusCode);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }
}
