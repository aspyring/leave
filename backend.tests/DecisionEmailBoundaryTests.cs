using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Npgsql;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Proves that notification work cannot extend a decision transaction or change its outcome.</summary>
public sealed class DecisionEmailBoundaryTests : NotificationFixture
{
    /// <summary>Checks the committed refund and acquires the employee lock while the API still awaits delivery.</summary>
    [Fact]
    public async Task SenderRunsOutsideTransactionAndEmployeeLock()
    {
        Clock.Now = Now;
        using var manager = await SignInAsync(this, "manager");
        var id = await SeedAsync(this, new(2027, 3, 16), new(2027, 3, 16));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Deliver = token =>
        {
            entered.SetResult();
            return release.Task.WaitAsync(token);
        };
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var decision = DecideAsync(manager, id, "reject", new { reviewedVersion = 1, reason = "Cover" });
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await using var transaction = await connection.BeginTransactionAsync();
            // NOWAIT fails immediately if the decision still owns the row. This independent session must
            // already see both the terminal request and the full allowance, not just tracked EF changes.
            await using var command = new NpgsqlCommand("""
                SELECT b.remaining_days FROM users u
                JOIN leave_requests r ON r.employee_id = u.id
                JOIN leave_balances b ON b.employee_id = u.id AND b.leave_type_code = r.leave_type_code
                WHERE r.id = @id AND r.status = 'Rejected' AND r.version = 2 AND b.calendar_year = 2027
                    AND r.decided_at IS NOT NULL AND r.decided_by_id IS NOT NULL
                FOR UPDATE OF u NOWAIT
                """, connection, transaction);
            command.Parameters.AddWithValue("id", id);
            Assert.Equal(22m, await command.ExecuteScalarAsync());
            Assert.False(decision.IsCompleted);
        }
        finally
        {
            release.TrySetResult();
        }
        using var result = await decision;
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Single(Attempts);
        Assert.Contains(Logs.Messages, line => line.Contains("Local SMTP accepted"));
    }

    /// <summary>Exercises disabled capture, failed preparation, ambiguous SMTP errors and the overall deadline.</summary>
    /// <param name="mode">The isolated fault applied to this synthetic database or sender.</param>
    [Theory]
    [InlineData("disabled")]
    [InlineData("lookup")]
    [InlineData("address")]
    [InlineData("smtp")]
    [InlineData("timeout")]
    public async Task SavedRejectionSurvivesNotificationFailure(string mode)
    {
        Clock.Now = Now;
        Policy = Policy with { Enabled = mode != "disabled" };
        using var manager = await SignInAsync(this, "manager");
        var id = await SeedAsync(this, new(2027, 3, 16), new(2027, 3, 16));
        if (mode is "lookup" or "address")
        {
            // In a disposable database only, simulate a role change after validation or a malformed account.
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(mode == "address"
                ? "UPDATE users SET email = 'invalid mailbox' WHERE email = 'employee1@example.test'"
                : """
                  CREATE FUNCTION change_reviewer() RETURNS trigger LANGUAGE plpgsql AS $$
                  BEGIN
                      UPDATE users SET role = 'Employee' WHERE id = NEW.decided_by_id;
                      RETURN NEW;
                  END; $$;
                  CREATE TRIGGER change_reviewer AFTER UPDATE ON leave_requests
                      FOR EACH ROW EXECUTE FUNCTION change_reviewer();
                  """, connection);
            await command.ExecuteNonQueryAsync();
        }
        Deliver = token => mode == "timeout" ? Task.Delay(Timeout.Infinite, token)
            : throw new IOException("Private SMTP marker employee1@example.test Demo Manager");
        var time = Stopwatch.StartNew();
        using var result = await DecideAsync(manager, id, "reject",
            new { reviewedVersion = 1, reason = "Private reason marker" }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        if (mode == "timeout") Assert.InRange(time.Elapsed.TotalSeconds, 2.8, 7);
        Assert.Equal(mode is "smtp" or "timeout" ? 1 : 0, Attempts.Count);
        Assert.Equal(LeaveStatus.Rejected, (await ReadRequestAsync(this, id)).Status);
        await BalanceAssertions.CheckAsync(this);
        Assert.Equal(mode != "disabled", Logs.Messages.Any(line => line.Contains("Decision email unconfirmed")));
        if (mode == "timeout") Assert.Contains(Logs.Messages, line => line.Contains("Timeout"));
        Assert.DoesNotContain(Logs.Messages, line => line.Contains("Private") || line.Contains("employee1@example.test")
            || line.Contains("Demo Manager") || line.Contains("Demo Employee"));
    }

    /// <summary>Cancels the browser only after the sender starts, then observes the independent delivery token.</summary>
    [Fact]
    public async Task BrowserAbortDoesNotCancelCommittedNotification()
    {
        Clock.Now = Now;
        using var manager = await SignInAsync(this, "manager");
        var id = await SeedAsync(this, new(2027, 3, 16), new(2027, 3, 16));
        using var abort = new CancellationTokenSource();
        var observed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Deliver = token =>
        {
            abort.Cancel();
            observed.SetResult(token.CanBeCanceled && !token.IsCancellationRequested);
            return Task.CompletedTask;
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Requests}/{id}/approve")
        {
            Content = JsonContent.Create(new { reviewedVersion = 1 })
        };
        request.Headers.Add("Origin", "http://localhost:3000");
        request.Headers.Add("X-CSRF-Protection", "1");
        try
        {
            using var response = await manager.SendAsync(request, abort.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        catch (OperationCanceledException) when (abort.IsCancellationRequested)
        {
            // The disconnected client need not receive the response.
        }
        Assert.True(await observed.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Single(Attempts);
        Assert.Equal(LeaveStatus.Approved, (await ReadRequestAsync(this, id)).Status);
    }
}
