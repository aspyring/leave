using System.Diagnostics;
using Npgsql;

namespace Leave.Api.Tests;

internal static class LeaveLockTestData
{
    internal static async Task LockEmployeeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        await using var command = new NpgsqlCommand(
            "SELECT id FROM users WHERE email = 'employee1@example.test' FOR UPDATE", connection, transaction);
        Assert.IsType<long>(await command.ExecuteScalarAsync());
    }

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
