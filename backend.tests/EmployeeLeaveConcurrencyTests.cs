using static Leave.Api.Tests.LeaveLockTestData;
using System.Net;
using Leave.Api.Auth;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>
/// Verifies the lock boundary for submissions using separate connections to the same test database.
/// </summary>
public sealed class EmployeeLeaveConcurrencyTests : IClassFixture<ApiFixture>, IDisposable
{
    /// <summary>The class fixture that owns the isolated test host and clock.</summary>
    private readonly ApiFixture fixture;
    /// <summary>The host connection pool used for independent blocking transactions and fault injection.</summary>
    private NpgsqlDataSource DataSource => fixture.Factory.Services.GetRequiredService<NpgsqlDataSource>();

    /// <summary>Fixes the business date and token clock before creating authenticated clients.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    public EmployeeLeaveConcurrencyTests(ApiFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    /// <summary>Restores the shared clock so later cases do not inherit a simulated time.</summary>
    public void Dispose() => fixture.Clock.Now = null;

    /// <summary>
    /// Queues two writers before release. Overlapping dates admit one request; disjoint dates admit both
    /// regardless of which client wins.
    /// </summary>
    /// <param name="secondDate">The date that controls whether the two submissions overlap.</param>
    /// <param name="expectedSecondOutcome">The other result besides one guaranteed creation, independent of response order.</param>
    /// <param name="expectedRows">The expected number of stored requests in the tested range.</param>
    [Theory]
    [InlineData("2027-05-04", HttpStatusCode.Conflict, 1)]
    [InlineData("2027-05-11", HttpStatusCode.Created, 2)]
    public async Task WaitingWritersRecheckCommittedState(string secondDate, HttpStatusCode expectedSecondOutcome,
        int expectedRows)
    {
        using var first = await SignInAsync(fixture, "employee1");
        using var second = await SignInAsync(fixture, "employee1");
        var overlapping = expectedSecondOutcome == HttpStatusCode.Conflict;
        var firstDate = overlapping ? "2027-05-04" : "2027-05-10";
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);

        // Start both requests before release and require PostgreSQL to report their wait chain.
        var firstRequest = SubmitAsync(first, Submission(firstDate, firstDate));
        var secondRequest = SubmitAsync(second, Submission(secondDate, secondDate, "Sick"));
        try
        {
            await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 2);
        }
        finally
        {
            await transaction.RollbackAsync();
        }

        using var firstResponse = await firstRequest;
        using var secondResponse = await secondRequest;
        var outcomes = new[] { firstResponse.StatusCode, secondResponse.StatusCode };
        Assert.Equal(new[] { HttpStatusCode.Created, expectedSecondOutcome }.Order(), outcomes.Order());
        Assert.Equal(expectedRows, (await ReadDatabaseAsync(fixture)).Count(row =>
            row.StartDate >= DateOnly.Parse(firstDate) && row.StartDate <= DateOnly.Parse(secondDate)));
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>Shows that locking one employee does not prevent another from reserving the same dates.</summary>
    [Fact]
    public async Task OtherEmployeeCanSubmitWhileFirstEmployeeIsLocked()
    {
        using var first = await SignInAsync(fixture, "employee1");
        using var second = await SignInAsync(fixture, "employee2");
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var submission = Submission("2027-05-18", "2027-05-18");
        using var independent = await SubmitAsync(second, submission);
        Assert.Equal(HttpStatusCode.Created, independent.StatusCode);

        await transaction.RollbackAsync();
        using var sameDates = await SubmitAsync(first, submission);
        Assert.Equal(HttpStatusCode.Created, sameDates.StatusCode);
        Assert.Equal(2, (await ReadDatabaseAsync(fixture)).Where(row => row.StartDate == new DateOnly(2027, 5, 18))
            .Select(row => row.EmployeeId).Distinct().Count());
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>
    /// Distinguishes a storage timeout from a business conflict and verifies a new attempt after release.
    /// </summary>
    [Fact]
    public async Task LockTimeoutIsSafeAndSubsequentSubmissionCanSucceed()
    {
        using var employee = await SignInAsync(fixture, "employee1");
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var submission = Submission("2027-05-25", "2027-05-25");
        var pending = SubmitAsync(employee, submission);
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 1);
        using var timedOut = await pending;

        Assert.Equal(HttpStatusCode.InternalServerError, timedOut.StatusCode);
        Assert.Equal("application/problem+json", timedOut.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(await ReadDatabaseAsync(fixture), row => row.StartDate == new DateOnly(2027, 5, 25));
        await transaction.RollbackAsync();

        using var retried = await SubmitAsync(employee, submission);
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
        await BalanceAssertions.CheckAsync(fixture);
    }

    /// <summary>
    /// Forces an error after insertion, checks that neither the row nor the charge survives, then removes the
    /// trigger and retries.
    /// </summary>
    [Fact]
    public async Task WriteFailureRollsBackAndReleasesEmployeeLock()
    {
        using var employee = await SignInAsync(fixture, "employee1");
        await using var installFailure = DataSource.CreateCommand("""
            CREATE FUNCTION fail_test_leave_insert() RETURNS trigger LANGUAGE plpgsql AS $test$
            BEGIN
                RAISE EXCEPTION 'Synthetic database failure marker';
            END;
            $test$;
            CREATE TRIGGER fail_test_leave_insert AFTER INSERT ON leave_requests
                FOR EACH ROW WHEN (NEW.start_date = DATE '2027-06-01') EXECUTE FUNCTION fail_test_leave_insert();
            """);
        await installFailure.ExecuteNonQueryAsync();
        var submission = Submission("2027-06-01", "2027-06-01");

        using var failed = await SubmitAsync(employee, submission);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.DoesNotContain("Synthetic database failure marker", await failed.Content.ReadAsStringAsync());
        Assert.DoesNotContain(await ReadDatabaseAsync(fixture), row => row.StartDate == new DateOnly(2027, 6, 1));

        await using var removeFailure = DataSource.CreateCommand("""
            DROP TRIGGER fail_test_leave_insert ON leave_requests;
            DROP FUNCTION fail_test_leave_insert();
            """);
        await removeFailure.ExecuteNonQueryAsync();

        await BalanceAssertions.CheckAsync(fixture);
        using var retried = await SubmitAsync(employee, submission);
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
    }
}
