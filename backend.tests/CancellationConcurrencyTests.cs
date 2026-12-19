using System.Net;
using Leave.Api.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.LeaveLockTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

public sealed class CancellationConcurrencyTests : IClassFixture<ApiFixture>, IDisposable
{
    private readonly ApiFixture fixture;
    private NpgsqlDataSource DataSource => fixture.Factory.Services.GetRequiredService<NpgsqlDataSource>();
    private static readonly DateOnly Day = new(2027, 9, 1);

    public CancellationConcurrencyTests(ApiFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    public void Dispose() => fixture.Clock.Now = null;

    [Theory]
    [InlineData("cancel", true, LeaveStatus.Cancelled)]
    [InlineData("approve", true, LeaveStatus.Cancelled)]
    [InlineData("approve", false, LeaveStatus.Approved)]
    [InlineData("reject", true, LeaveStatus.Cancelled)]
    [InlineData("reject", false, LeaveStatus.Rejected)]
    [InlineData("submit", true, LeaveStatus.Cancelled)]
    [InlineData("submit", false, LeaveStatus.Cancelled)]
    public async Task WritersSerializeInLockOrder(string action, bool cancelFirst, LeaveStatus expected)
    {
        using var owner = await SignInAsync(fixture, "employee1");
        using var other = await SignInAsync(fixture, action is "cancel" or "submit" ? "employee1" : "manager");
        var day = action == "submit" ? Day.AddDays(cancelFirst ? 1 : 2) : Day;
        var id = await SeedAsync(fixture, day, day);
        var date = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        Task<HttpResponseMessage> Compete() => action switch
        {
            "cancel" => CancelAsync(other, id, 1),
            "submit" => SubmitAsync(other, Submission(date, date, "Sick")),
            "approve" => DecideAsync(other, id, action, new { reviewedVersion = 1 }),
            "reject" => DecideAsync(other, id, action, new { reviewedVersion = 1, reason = "Coverage" }),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var first = cancelFirst ? CancelAsync(owner, id, 1) : Compete();
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 1);
        var second = cancelFirst ? Compete() : CancelAsync(owner, id, 1);
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 2);
        await transaction.RollbackAsync();

        using var cancellation = await (cancelFirst ? first : second);
        using var competitor = await (cancelFirst ? second : first);
        Assert.Equal(expected == LeaveStatus.Cancelled ? HttpStatusCode.OK : HttpStatusCode.Conflict, cancellation.StatusCode);
        if (action == "submit")
        {
            Assert.Equal(cancelFirst ? HttpStatusCode.Created : HttpStatusCode.Conflict, competitor.StatusCode);
            var rows = (await ReadDatabaseAsync(fixture)).Where(row => row.StartDate == day).ToArray();
            Assert.Equal(cancelFirst ? 2 : 1, rows.Length);
            if (cancelFirst) Assert.Equal(LeaveStatus.Pending, rows.Single(row => row.Id != id).Status);
        }
        else
        {
            Assert.Equal(cancelFirst ? HttpStatusCode.Conflict : HttpStatusCode.OK, competitor.StatusCode);
        }
        var saved = await ReadRequestAsync(fixture, id);
        Assert.Equal(expected, saved.Status);
        Assert.Equal(2, saved.Version);
        Assert.Equal(expected == LeaveStatus.Rejected ? "Coverage" : null, saved.RejectionReason);
        Assert.Equal(expected != LeaveStatus.Cancelled, saved.DecidedById.HasValue);
        Assert.Equal(expected != LeaveStatus.Cancelled, saved.DecidedAt.HasValue);
        await BalanceAssertions.CheckAsync(fixture);
    }

    [Fact]
    public async Task LockTimeoutIsNotAStateConflict()
    {
        using var owner = await SignInAsync(fixture, "employee1");
        var id = await SeedAsync(fixture, Day, Day);
        var before = await ReadRequestAsync(fixture, id);
        await using var blocker = await DataSource.OpenConnectionAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await LockEmployeeAsync(blocker, transaction);
        var waiting = CancelAsync(owner, id, 1);
        await WaitForBlockedWritersAsync(DataSource, blocker.ProcessID, 1);
        using var failed = await waiting;
        await AssertProblemAsync(failed, HttpStatusCode.InternalServerError);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        await transaction.RollbackAsync();
        using var retry = await CancelAsync(owner, id, 1);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        await BalanceAssertions.CheckAsync(fixture);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedOrSuppressedWriteRollsBackAndReleasesLock(bool suppress)
    {
        using var owner = await SignInAsync(fixture, "employee1");
        var id = await SeedAsync(fixture, Day, Day);
        var before = await ReadRequestAsync(fixture, id);
        await using var install = DataSource.CreateCommand($"""
            CREATE FUNCTION fail_cancel() RETURNS trigger LANGUAGE plpgsql AS $test$
            BEGIN
                IF TG_WHEN = 'BEFORE' THEN RETURN NULL; END IF;
                RAISE EXCEPTION 'Synthetic cancellation failure';
            END;
            $test$;
            CREATE TRIGGER fail_cancel {(suppress ? "BEFORE" : "AFTER")} UPDATE ON leave_requests
                FOR EACH ROW EXECUTE FUNCTION fail_cancel();
            """);
        await install.ExecuteNonQueryAsync();
        try
        {
            using var failed = await CancelAsync(owner, id, 1);
            await AssertProblemAsync(failed, HttpStatusCode.InternalServerError);
            Assert.DoesNotContain("Synthetic cancellation failure", await failed.Content.ReadAsStringAsync());
            Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        }
        finally
        {
            await using var remove = DataSource.CreateCommand("""
                DROP TRIGGER fail_cancel ON leave_requests;
                DROP FUNCTION fail_cancel();
                """);
            await remove.ExecuteNonQueryAsync();
        }
        await BalanceAssertions.CheckAsync(fixture);
        using var retry = await CancelAsync(owner, id, 1);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }
}
