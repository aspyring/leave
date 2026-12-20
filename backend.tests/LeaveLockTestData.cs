using System.Diagnostics;
using Npgsql;

namespace Leave.Api.Tests;

/// <summary>Coordinates real database contention rather than inferring writer order from elapsed time.</summary>
internal static class LeaveLockTestData
{
    /// <summary>Holds the first synthetic employee row until the test releases its independent transaction.</summary>
    /// <param name="connection">The open blocking connection.</param>
    /// <param name="transaction">The test-owned transaction on that connection.</param>
    /// <returns>A task that verifies the lock target exists.</returns>
    internal static async Task LockEmployeeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        await using var command = new NpgsqlCommand(
            "SELECT id FROM users WHERE email = 'employee1@example.test' FOR UPDATE", connection, transaction);
        Assert.IsType<long>(await command.ExecuteScalarAsync());
    }

    /// <summary>
    /// Polls PostgreSQL for direct and indirect waiters before releasing a blocker. The delay spaces
    /// observations; only the database wait graph establishes readiness.
    /// </summary>
    /// <param name="dataSource">The pool used to observe from another session.</param>
    /// <param name="blockerPid">The PostgreSQL process identifier at the root of the wait chain.</param>
    /// <param name="expected">The minimum number of waiting sessions, excluding the blocker.</param>
    /// <returns>A task that fails the case if the wait chain is not observed within the coordination window.</returns>
    internal static async Task WaitForBlockedWritersAsync(NpgsqlDataSource dataSource, int blockerPid, int expected)
    {
        // A second waiter can be queued behind the first waiter, rather than directly behind the blocker.
        await using var command = dataSource.CreateCommand("""
            WITH RECURSIVE waiting(pid) AS (
                SELECT @blocker
                UNION
                SELECT activity.pid FROM pg_stat_activity AS activity JOIN waiting
                    ON waiting.pid = ANY(pg_blocking_pids(activity.pid))
            )
            SELECT count(*) - 1 FROM waiting
            """);
        command.Parameters.AddWithValue("blocker", blockerPid);
        var time = Stopwatch.StartNew();
        do
        {
            if ((long)(await command.ExecuteScalarAsync())! >= expected)
            {
                return;
            }
            await Task.Delay(20);
        } while (time.Elapsed < TimeSpan.FromSeconds(2));

        Assert.Fail($"PostgreSQL did not report {expected} blocked writer(s) before the command timeout.");
    }
}
