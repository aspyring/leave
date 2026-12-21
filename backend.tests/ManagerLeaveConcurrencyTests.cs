using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Auth;
using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.LeaveLockTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Tests stale reviews and rollback when independent reviewers or employee submissions contend.</summary>
public sealed class ManagerLeaveConcurrencyTests : IClassFixture<NotificationFixture>, IDisposable
{
    /// <summary>The class fixture that owns the isolated test host and clock.</summary>
    private readonly NotificationFixture fixture;
    /// <summary>The host connection pool used for independent blocking transactions and fault injection.</summary>
    private NpgsqlDataSource DataSource => fixture.Factory.Services.GetRequiredService<NpgsqlDataSource>();
    /// <summary>The synthetic request date reserved for these cases.</summary>
    private static readonly DateOnly Date = new(2027, 8, 2);

    /// <summary>Fixes the business date and token clock before creating authenticated clients.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    public ManagerLeaveConcurrencyTests(NotificationFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    /// <summary>Restores the shared clock so later cases do not inherit a simulated time.</summary>
    public void Dispose() => fixture.Clock.Now = null;

    /// <summary>Creates a unique reviewer so the saved decision can be attributed to the actual winner.</summary>
    /// <returns>An independent signed-in client for the caller to dispose.</returns>
    private async Task<HttpClient> SignInSecondManagerAsync()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = $"reviewer-{Guid.NewGuid():N}";
        var user = new User
        {
            Email = $"{account}@example.test", DisplayName = "Second reviewer", Role = UserRole.Manager, PasswordHash = ""
        };
        user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>()
            .HashPassword(user, ApiFixture.DemoPassword);
        database.Users.Add(user);
        await database.SaveChangesAsync();
        return await SignInAsync(fixture, account);
    }

    /// <summary>
    /// Starts both reviews from the same version. Either may win, but the saved identity, reason, timestamp and
    /// revision must agree with that one response.
    /// </summary>
    /// <param name="firstAction">The original reviewer's proposed action.</param>
    /// <param name="secondAction">The independent reviewer's proposed action.</param>
    [Theory]
    [InlineData("approve", "approve")]
    [InlineData("approve", "reject")]
    [InlineData("reject", "reject")]
    public async Task CompetingReviewersPersistOnlyTheWinner(string firstAction, string secondAction)
    {
        using var first = await SignInAsync(fixture, "manager");
        using var second = await SignInSecondManagerAsync();
        var firstId = (await first.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!.Id;
        var secondId = (await second.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me"))!.Id;
        Assert.NotEqual(firstId, secondId);
        var id = await SeedAsync(fixture, Date, Date);
        var review = (await first.GetFromJsonAsync<ManagerLeaveRequestResponse>($"{Requests}/{id}"))!;
        Assert.Equal(review, await second.GetFromJsonAsync<ManagerLeaveRequestResponse>($"{Requests}/{id}"));
        fixture.Clock.Now = Now.AddMinutes(10);

        object Input(string action, string reason) => action == "approve"
            ? new { reviewedVersion = review.Version } : new { reviewedVersion = review.Version, reason };
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var a = DecideAsync(first, id, firstAction, Input(firstAction, "First reason"));
        var b = DecideAsync(second, id, secondAction, Input(secondAction, "Second reason"));
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 2);
        await transaction.RollbackAsync();

        using var firstResponse = await a;
        using var secondResponse = await b;
        // Neither client is guaranteed to win here. Derive the expected audit fields from the actual successful
        // response, not the order in which tasks were started.
        var firstWon = firstResponse.StatusCode == HttpStatusCode.OK;
        var winner = firstWon ? firstResponse : secondResponse;
        var loser = firstWon ? secondResponse : firstResponse;
        Assert.Equal(HttpStatusCode.OK, winner.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
        var approved = (firstWon ? firstAction : secondAction) == "approve";
        var saved = await ReadRequestAsync(fixture, id);
        Assert.Equal(approved ? LeaveStatus.Approved : LeaveStatus.Rejected, saved.Status);
        Assert.Equal(firstWon ? firstId : secondId, saved.DecidedById);
        // The losing reviewer must see the winner's decision, never a second outcome.
        var observer = firstWon ? second : first;
        var history = await observer.GetFromJsonAsync<ManagerDecisionResponse[]>($"{Requests}/history");
        var entry = Assert.Single(history!, row => row.Request.Id == id);
        Assert.Equal(saved.DecidedById, entry.Request.DecidedById);
        Assert.Equal(saved.RejectionReason, entry.Request.RejectionReason);
        Assert.Equal(approved ? null : firstWon ? "First reason" : "Second reason", saved.RejectionReason);
        Assert.Equal(Now.AddMinutes(10).UtcDateTime, saved.DecidedAt);
        Assert.Equal(saved.DecidedAt, saved.UpdatedAt);
        Assert.Equal(review.Version + 1, saved.Version);
        var outcome = await winner.Content.ReadFromJsonAsync<LeaveRequestResponse>();
        Assert.Equal(saved.DecidedById, outcome!.DecidedById);
        Assert.Equal(saved.Version, outcome.Version);
        var email = Assert.Single(fixture.ForRequest(id));
        Assert.Contains(firstWon ? "Demo Manager" : "Second reviewer", email.TextBody);
        Assert.Equal($"Leave request #{id} {saved.Status.ToString().ToLowerInvariant()}", email.Subject);
        if (!approved) Assert.Contains(saved.RejectionReason!, email.TextBody);
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>
    /// Changes only the version to exercise the post-lock check and the conditional database update separately.
    /// </summary>
    /// <param name="blockEmployee">True to delay the read at the owner lock, false to block the update on the request row.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangedPendingVersionBlocksDecisionBeforeOrDuringSave(bool blockEmployee)
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await using var change = new NpgsqlCommand(
            "UPDATE leave_requests SET version = version + 1 WHERE id = @id", blocker, transaction);
        change.Parameters.AddWithValue("id", id);
        if (blockEmployee)
        {
            await LockEmployeeAsync(blocker, transaction);
        }
        else
        {
            // Simulate a non-cooperating writer: EF sees v1 on read but the UPDATE must match v2 after commit.
            Assert.Equal(1, await change.ExecuteNonQueryAsync());
        }
        var pending = DecideAsync(manager, id, "approve", new { reviewedVersion = before.Version });
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 1);
        if (blockEmployee)
        {
            Assert.Equal(1, await change.ExecuteNonQueryAsync());
        }
        await transaction.CommitAsync();
        using var response = await pending;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        before.Version++;
        Assert.Empty(fixture.ForRequest(id));
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>
    /// Queues a decision and overlapping submission in a controlled order. Only a prior rejection frees the
    /// dates.
    /// </summary>
    /// <param name="action">The manager action to exercise.</param>
    /// <param name="decideFirst">Whether the manager queues first.</param>
    /// <param name="date">The calendar date shared across categories.</param>
    /// <param name="submissionStatus">The expected outcome given the lock order and decision.</param>
    [Theory]
    [InlineData("approve", true, "2027-08-09", HttpStatusCode.Conflict)]
    [InlineData("reject", true, "2027-08-10", HttpStatusCode.Created)]
    [InlineData("reject", false, "2027-08-11", HttpStatusCode.Conflict)]
    public async Task SubmissionAndDecisionUseTheSameEmployeeLock(string action, bool decideFirst, string date,
        HttpStatusCode submissionStatus)
    {
        using var manager = await SignInAsync(fixture, "manager");
        using var employee = await SignInAsync(fixture, "employee1");
        var day = DateOnly.Parse(date);
        var id = await SeedAsync(fixture, day, day);
        object input = action == "approve" ? new { reviewedVersion = 1 }
            : new { reviewedVersion = 1, reason = "Unavailable" };
        // Defer both calls so the same pair of operations can be placed in either order behind the blocker.
        Task<HttpResponseMessage> Decide() => DecideAsync(manager, id, action, input);
        Task<HttpResponseMessage> Submit() => SubmitAsync(employee, Submission(date, date, "Sick"));

        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var first = decideFirst ? Decide() : Submit();
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 1);
        var second = decideFirst ? Submit() : Decide();
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 2);
        await transaction.RollbackAsync();
        using var decision = await (decideFirst ? first : second);
        using var submission = await (decideFirst ? second : first);
        Assert.Equal(HttpStatusCode.OK, decision.StatusCode);
        Assert.Equal(submissionStatus, submission.StatusCode);
        var rows = (await ReadDatabaseAsync(fixture)).Where(row => row.StartDate == day).ToArray();
        Assert.Equal(action == "approve" ? LeaveStatus.Approved : LeaveStatus.Rejected, rows.Single(row => row.Id == id).Status);
        Assert.Equal(submissionStatus == HttpStatusCode.Created ? 2 : 1, rows.Length);
        Assert.True(rows.Count(row => row.Status is LeaveStatus.Pending or LeaveStatus.Approved) <= 1);
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>
    /// Keeps one employee blocked through timeout while another proceeds, then verifies the untouched request
    /// can be decided.
    /// </summary>
    [Fact]
    public async Task TimeoutLeavesRequestUnchangedWithoutBlockingAnotherEmployee()
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var other = await SeedAsync(fixture, Date, Date, account: "employee2");
        var before = await ReadRequestAsync(fixture, id);
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var input = new { reviewedVersion = 1 };
        var waiting = DecideAsync(manager, id, "approve", input);
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 1);
        using var independent = await DecideAsync(manager, other, "approve", input);
        Assert.Equal(HttpStatusCode.OK, independent.StatusCode);
        using var timeout = await waiting;
        Assert.Empty(fixture.ForRequest(id));
        Assert.Equal(HttpStatusCode.InternalServerError, timeout.StatusCode);
        Assert.Equal("application/problem+json", timeout.Content.Headers.ContentType?.MediaType);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        await transaction.RollbackAsync();
        using var retry = await DecideAsync(manager, id, "approve", input);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>
    /// Checks that a trigger which suppresses or fails an update causes a safe server error, not a stale-review
    /// conflict. Removing the trigger permits a new attempt.
    /// </summary>
    /// <param name="suppress">True to suppress an update, false to raise a database error.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedOrSuppressedUpdateIsNotAConflictAndReleasesLock(bool suppress)
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        var input = new { reviewedVersion = 1, reason = $"Private test reason {id}" };
        await using var install = DataSource.CreateCommand($"""
            CREATE FUNCTION fail_test_decision() RETURNS trigger LANGUAGE plpgsql AS $test$
            BEGIN
                IF TG_WHEN = 'BEFORE' THEN RETURN NULL; END IF;
                RAISE EXCEPTION 'Synthetic update failure marker: %', NEW.rejection_reason;
            END;
            $test$;
            CREATE TRIGGER fail_test_decision {(suppress ? "BEFORE" : "AFTER")} UPDATE ON leave_requests
                FOR EACH ROW WHEN (NEW.id = {id}) EXECUTE FUNCTION fail_test_decision();
            """);
        await install.ExecuteNonQueryAsync();
        try
        {
            using var failed = await DecideAsync(manager, id, "reject", input);
            Assert.Empty(fixture.ForRequest(id));
            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            var body = await failed.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Synthetic update failure marker", body);
            Assert.DoesNotContain(input.reason, body);
            var trace = JsonSerializer.Deserialize<JsonElement>(body).GetProperty("traceId").GetString();
            Assert.False(string.IsNullOrWhiteSpace(trace));
            Assert.Contains(fixture.Logs.Messages, line => line.Contains("Unexpected API error", StringComparison.Ordinal)
                && line.Contains(trace, StringComparison.Ordinal));
            Assert.False(fixture.Logs.Messages.Any(line => line.Contains(input.reason, StringComparison.Ordinal)),
                "A database exception disclosed the synthetic rejection reason in application logs.");
            Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        }
        finally
        {
            await using var remove = DataSource.CreateCommand("""
                DROP TRIGGER fail_test_decision ON leave_requests;
                DROP FUNCTION fail_test_decision();
                """);
            await remove.ExecuteNonQueryAsync();
        }
        await BalanceAssertions.CheckAsync(fixture);
        using var retry = await DecideAsync(manager, id, "reject", input);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }
}
