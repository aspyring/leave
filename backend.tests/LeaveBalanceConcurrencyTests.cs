using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.LeaveLockTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>
/// Recreates contention over an allowance independently of date conflicts and checks both sides of each
/// transaction.
/// </summary>
public sealed class LeaveBalanceConcurrencyTests : ApiFixture
{
    /// <summary>The host connection pool used for independent blocking transactions and fault injection.</summary>
    private NpgsqlDataSource Source => Factory.Services.GetRequiredService<NpgsqlDataSource>();

    /// <summary>
    /// Blocks two fresh hosts on the same employee after deleting one balance. Both must start with the
    /// original charge accounted for once.
    /// </summary>
    [Fact]
    public async Task TwoRestartingHostsReconcileOneMissingReservation()
    {
        var day = new DateOnly(2027, 4, 5);
        await SeedAsync(this, day, day);
        await using var remove = Source.CreateCommand("""
            DELETE FROM leave_balances WHERE calendar_year = 2027 AND leave_type_code = 'Annual'
            AND employee_id = (SELECT id FROM users WHERE email = 'employee1@example.test')
            """);
        Assert.Equal(1, await remove.ExecuteNonQueryAsync());
        await using var a = Factory.WithWebHostBuilder(_ => { });
        await using var b = Factory.WithWebHostBuilder(_ => { });
        await using var blocker = await Source.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        // Creating each client starts its host synchronously. Separate tasks let both reach the database barrier
        // before either completes.
        var first = Task.Run(() => a.CreateClient());
        var second = Task.Run(() => b.CreateClient());
        await WaitForBlockedWritersAsync(Source, blocker.ProcessID, 2);
        await transaction.RollbackAsync();
        using var firstClient = await first;
        using var secondClient = await second;
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>
    /// Queues the second call only after observing the first blocked writer. Releases both and independently
    /// checks stored consumption.
    /// </summary>
    /// <param name="first">Starts the first authenticated operation.</param>
    /// <param name="second">Starts the competing operation.</param>
    /// <param name="expectedFirst">The expected status of the first queued call.</param>
    /// <param name="expectedSecond">The expected status after the first operation completes.</param>
    /// <returns>A task completing after both responses and the database checks.</returns>
    private async Task RaceAsync(Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second,
        HttpStatusCode expectedFirst, HttpStatusCode expectedSecond)
    {
        await using var blocker = await Source.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var a = first();
        await WaitForBlockedWritersAsync(Source, blocker.ProcessID, 1);
        var b = second();
        await WaitForBlockedWritersAsync(Source, blocker.ProcessID, 2);
        await transaction.RollbackAsync();

        using var one = await a;
        using var two = await b;
        Assert.Equal(expectedFirst, one.StatusCode);
        Assert.Equal(expectedSecond, two.StatusCode);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>
    /// Both ranges cost one working day and intersect only on a holiday. The second writer must
    /// still see the calendar conflict after waiting for the first employee transaction to commit.
    /// </summary>
    [Fact]
    public async Task SharedHolidaySerialisesOverlappingRequests()
    {
        Clock.Now = Now;
        using var first = await SignInAsync(this, "employee1");
        using var second = await SignInAsync(this, "employee1");
        await RaceAsync(() => SubmitAsync(first, Submission("2027-03-11", "2027-03-12")),
            () => SubmitAsync(second, Submission("2027-03-12", "2027-03-15", "Sick")),
            HttpStatusCode.Created, HttpStatusCode.Conflict);
        var saved = Assert.Single(await ReadDatabaseAsync(this));
        Assert.Equal("Annual", saved.LeaveTypeCode);
        Assert.Equal(1, saved.DaysTaken);
    }

    /// <summary>
    /// Spends twenty days first. Only one of two disjoint two-day requests can then succeed, even when the
    /// balance must be rebuilt.
    /// </summary>
    /// <param name="missing">Whether to remove the row while preserving the original consumption.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NonOverlappingSubmissionsCompeteForLastTwoDays(bool missing)
    {
        Clock.Now = Now;
        using var a = await SignInAsync(this, "employee1");
        using var b = await SignInAsync(this, "employee1");
        using var initial = await SubmitAsync(a, Submission("2027-04-02", "2027-04-30"));
        Assert.Equal(HttpStatusCode.Created, initial.StatusCode);
        if (missing)
        {
            await using var remove = Source.CreateCommand("""
                DELETE FROM leave_balances WHERE calendar_year = 2027 AND leave_type_code = 'Annual'
                AND employee_id = (SELECT id FROM users WHERE email = 'employee1@example.test')
                """);
            Assert.Equal(1, await remove.ExecuteNonQueryAsync());
        }
        await RaceAsync(() => SubmitAsync(a, Submission("2027-05-03", "2027-05-04")),
            () => SubmitAsync(b, Submission("2027-05-10", "2027-05-11")), HttpStatusCode.Created, HttpStatusCode.BadRequest);
        Assert.Equal(2, (await ReadDatabaseAsync(this)).Length);
    }

    /// <summary>
    /// Exhausts the allowance before racing a refund against another request. Only a refund queued first
    /// permits the submission.
    /// </summary>
    /// <param name="action">The refund route, either rejection or cancellation.</param>
    /// <param name="restoreFirst">Whether to queue the refund before the new submission.</param>
    [Theory]
    [InlineData("reject", true)]
    [InlineData("reject", false)]
    [InlineData("cancel", true)]
    [InlineData("cancel", false)]
    public async Task RestorationAndSubmissionObserveLockOrder(string action, bool restoreFirst)
    {
        Clock.Now = Now;
        using var owner = await SignInAsync(this, "employee1");
        using var reviewer = await SignInAsync(this, action == "reject" ? "manager" : "employee1");
        using var initial = await SubmitAsync(owner, Submission("2027-02-01", "2027-03-03"));
        var saved = (await initial.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        Assert.Equal(22, saved.DaysTaken);
        // Start neither call until the race helper has acquired its independent blocker.
        Task<HttpResponseMessage> Restore() => action == "reject"
            ? DecideAsync(reviewer, saved.Id, action, new { reviewedVersion = 1, reason = "Unavailable" })
            : CancelAsync(reviewer, saved.Id, 1);
        Task<HttpResponseMessage> Submit() => SubmitAsync(owner, Submission("2027-04-05", "2027-04-06"));
        if (restoreFirst) await RaceAsync(Restore, Submit, HttpStatusCode.OK, HttpStatusCode.Created);
        else await RaceAsync(Submit, Restore, HttpStatusCode.BadRequest, HttpStatusCode.OK);
        Assert.Equal(restoreFirst ? 2 : 1, (await ReadDatabaseAsync(this)).Length);
    }

    /// <summary>
    /// Forces a balance update failure and checks the request, remaining days and safe diagnostics before
    /// removing the trigger and trying again.
    /// </summary>
    /// <param name="operation">The request mutation that should roll back with the balance.</param>
    /// <param name="suppress">True to suppress an update, false to raise a database error.</param>
    [Theory]
    [InlineData("submit", false)]
    [InlineData("reject", false)]
    [InlineData("cancel", false)]
    [InlineData("cancel", true)]
    public async Task FailedBalanceWriteRollsBackRequestAndReleasesLock(string operation, bool suppress)
    {
        Clock.Now = Now;
        using var owner = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        var day = new DateOnly(2027, 3, 1);
        var id = operation == "submit" ? 0 : await SeedAsync(this, day, day);
        Task<HttpResponseMessage> Act() => operation switch
        {
            "submit" => SubmitAsync(owner, Submission("2027-03-11", "2027-03-15")),
            "cancel" => CancelAsync(owner, id, 1),
            _ => DecideAsync(manager, id, "reject", new { reviewedVersion = 1, reason = "Private rejection marker" })
        };
        // Returning null from a BEFORE trigger suppresses the update without a provider exception. Both this and
        // an explicit error must abort the entire request transaction.
        await using var install = Source.CreateCommand($"""
            CREATE FUNCTION fail_balance() RETURNS trigger LANGUAGE plpgsql AS $test$
            BEGIN
                {(suppress ? "RETURN NULL;" : "RAISE EXCEPTION 'Private failure marker';")}
            END;
            $test$;
            CREATE TRIGGER fail_balance BEFORE UPDATE ON leave_balances FOR EACH ROW EXECUTE FUNCTION fail_balance();
            """);
        await install.ExecuteNonQueryAsync();
        using var failed = await Act();
        var trace = await AssertProblemAsync(failed, HttpStatusCode.InternalServerError);
        Assert.Contains(Logs.Messages, line => line.Contains(trace));
        Assert.DoesNotContain(Logs.Messages, line => line.Contains("Private failure") || line.Contains("Private rejection"));
        Assert.DoesNotContain("Private", await failed.Content.ReadAsStringAsync());
        if (id == 0) Assert.Empty(await ReadDatabaseAsync(this));
        else
        {
            var request = await ReadRequestAsync(this, id);
            Assert.Equal((LeaveStatus.Pending, 1), (request.Status, request.Version));
            Assert.Null(request.DecidedAt);
        }
        await BalanceAssertions.CheckAsync(this);
        await using var remove = Source.CreateCommand("DROP TRIGGER fail_balance ON leave_balances; DROP FUNCTION fail_balance()");
        await remove.ExecuteNonQueryAsync();
        using var retry = await Act();
        retry.EnsureSuccessStatusCode();
        await BalanceAssertions.CheckAsync(this);
    }
}
