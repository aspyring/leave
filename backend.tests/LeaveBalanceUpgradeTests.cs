using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Leave.Api.Tests;

// Each case starts its own Testcontainer. The application has not started when
// we create the MVP schema, so the upgrade exercises the real startup path.
/// <summary>
/// Verifies the upgrade from a populated request-only schema, including conditions that require human
/// review.
/// </summary>
public sealed class LeaveBalanceUpgradeTests : ApiFixture
{
    /// <summary>
    /// Applies only the first migration and inserts synthetic history covering all statuses. The first duration
    /// intentionally differs from the current weekday count.
    /// </summary>
    /// <returns>A caller-owned context connected to the isolated legacy database.</returns>
    private async Task<AppDbContext> LegacyAsync()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261217215335_InitialLeaveSchema");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO users (email, display_name, password_hash, role) VALUES
                ('employee1@example.test','Existing employee','unchanged','Employee'),
                ('manager@example.test','Existing manager','unchanged','Manager');
            INSERT INTO leave_types VALUES ('Annual','Annual leave'), ('Sick','Sick leave');
            INSERT INTO leave_requests (employee_id, leave_type_code, start_date, end_date, day_part,
                days_taken, status, decided_by_id, decided_at, rejection_reason, created_at, updated_at)
            VALUES
                (1,'Annual','2026-04-01','2026-04-03','FullDay',2,'Pending',NULL,NULL,NULL,now(),now()),
                (1,'Annual','2026-05-04','2026-05-08','FullDay',5,'Approved',2,now(),NULL,now(),now()),
                (1,'Annual','2026-05-11','2026-05-11','FullDay',1,'Rejected',2,now(),'private marker',now(),now()),
                (1,'Annual','2026-05-12','2026-05-12','FullDay',1,'Cancelled',NULL,NULL,NULL,now(),now()),
                (1,'Sick','2027-05-03','2027-05-03','FullDay',1,'Pending',NULL,NULL,NULL,now(),now());
            """);
        return db;
    }

    /// <summary>Captures every request column in stable order to detect even incidental history edits.</summary>
    /// <param name="db">The independent context used to inspect storage.</param>
    /// <returns>An ordered JSON snapshot for comparison across startup attempts.</returns>
    private static Task<string> HistoryAsync(AppDbContext db) =>
        db.Database.SqlQueryRaw<string>("""SELECT json_agg(r ORDER BY id)::text AS "Value" FROM leave_requests r""").SingleAsync();

    /// <summary>
    /// Checks saved charges, unchanged credentials and history, then removes one entitlement to test repeated
    /// initialisation.
    /// </summary>
    [Fact]
    public async Task UsesStoredDurationsAndOnlyFillsMissingAllocationsAcrossRestarts()
    {
        await using var db = await LegacyAsync();
        var history = await HistoryAsync(db);
        using var first = Factory.CreateClient();
        Assert.Equal(8, await db.LeaveBalances.CountAsync());
        Assert.Equal(1, await db.LeaveBalances.Where(b => b.EmployeeId == 1 && b.CalendarYear == 2027 &&
            b.LeaveTypeCode == "Sick").ExecuteDeleteAsync());

        await using var restart = Factory.WithWebHostBuilder(_ => { });
        using var second = restart.CreateClient();
        var rows = await db.LeaveBalances.AsNoTracking().ToListAsync();
        Assert.Equal(8, rows.Count);
        Assert.DoesNotContain(rows, b => b.EmployeeId == 2);
        Assert.Equal("unchanged", (await db.Users.SingleAsync(u => u.Id == 1)).PasswordHash);
        Assert.Equal(history, await HistoryAsync(db));
        foreach (var row in rows)
        {
            var used = (row.EmployeeId, row.CalendarYear, row.LeaveTypeCode) switch
            {
                (1, 2026, "Annual") => 7,
                (1, 2027, "Sick") => 1,
                _ => 0
            };
            Assert.Equal(row.LeaveTypeCode == "Annual" ? 22 : 15, row.AllocatedDays);
            Assert.Equal(row.AllocatedDays - used, row.RemainingDays);
        }
    }

    /// <summary>
    /// Injects unsupported history, excess usage or mismatched totals. Startup must stop without rewriting the
    /// conflicting records or disclosing private text.
    /// </summary>
    /// <param name="scenario">The deliberate inconsistency introduced before host startup.</param>
    /// <param name="message">The diagnostic fragment identifying the failure category.</param>
    [Theory]
    [InlineData("excess", "exceed")]
    [InlineData("year", "unsupported")]
    [InlineData("terminal", "unsupported")]
    [InlineData("remaining", "stored values")]
    [InlineData("allocation", "stored values")]
    public async Task BlocksInconsistentUpgradeWithoutRepairingHistory(string scenario, string message)
    {
        await using var db = await LegacyAsync();
        if (scenario == "excess")
            await db.Database.ExecuteSqlRawAsync("UPDATE leave_requests SET days_taken = 18 WHERE id = 1");
        else if (scenario is "year" or "terminal")
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE leave_requests SET start_date = DATE '2028-01-03', end_date = DATE '2028-01-03'
                WHERE id = {(scenario == "year" ? 1 : 4)}
                """);
        else
        {
            await db.Database.MigrateAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO leave_balances (employee_id, leave_type_code, calendar_year, allocated_days, remaining_days)
                VALUES (1, 'Annual', 2026, {(scenario == "allocation" ? 23 : 22)}, 16)
                """);
        }
        var history = await HistoryAsync(db);
        var failure = Assert.ThrowsAny<Exception>(() => Factory.CreateClient());
        Assert.Contains(message, failure.Message);
        Assert.DoesNotContain(Logs.Messages, line => line.Contains("private marker"));
        Assert.Equal(history, await HistoryAsync(db));
        var rows = await db.LeaveBalances.AsNoTracking().ToListAsync();
        if (scenario is "remaining" or "allocation")
        {
            var row = Assert.Single(rows);
            Assert.Equal(16, row.RemainingDays);
            Assert.Equal(scenario == "allocation" ? 23 : 22, row.AllocatedDays);
        }
        else Assert.Empty(rows);
    }
}
