using System.Net;
using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Upgrades a populated, balance-aware database in a dedicated PostgreSQL container.</summary>
public sealed class PublicHolidayUpgradeTests : ApiFixture
{
    /// <summary>Compares all request columns and the original entitlement, including terminal history.</summary>
    /// <param name="db">An independent connection to the test database.</param>
    /// <returns>A stable snapshot that includes versions, decisions and timestamps.</returns>
    private static Task<string> SnapshotAsync(AppDbContext db) => db.Database.SqlQueryRaw<string>("""
        SELECT json_build_array((SELECT json_agg(r ORDER BY id) FROM leave_requests r),
            (SELECT row_to_json(b) FROM leave_balances b WHERE employee_id = 1
                AND calendar_year = 2027 AND leave_type_code = 'Annual'))::text AS "Value"
        """).SingleAsync();

    /// <summary>
    /// Simulates a saved charge predating a calendar correction. The date is now a holiday, but
    /// reconstruction and cancellation must still use the original half alongside a full day.
    /// </summary>
    [Fact]
    public async Task HistoricalHalfSurvivesReconstructionAndRefund()
    {
        Clock.Now = Now;
        using var employee = await SignInAsync(this, "employee1");
        using var full = await SubmitAsync(employee, Submission("2027-03-11", "2027-03-11"));
        full.EnsureSuccessStatusCode();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO leave_requests (employee_id, leave_type_code, start_date, end_date, day_part,
                days_taken, status, created_at, updated_at)
            SELECT employee_id, 'Annual', '2027-03-10', '2027-03-10', 'Morning', 0.5, 'Pending', now(), now()
            FROM leave_requests;
            DELETE FROM leave_balances WHERE employee_id IN (SELECT employee_id FROM leave_requests)
                AND calendar_year = 2027 AND leave_type_code = 'Annual';
            """);
        await using var restart = Factory.WithWebHostBuilder(_ => { });
        using var client = restart.CreateClient();
        var half = Assert.Single(await ReadDatabaseAsync(this), r => r.DayPart == LeaveDayPart.Morning);
        Assert.Equal(0.5m, half.DaysTaken);
        await BalanceAssertions.CheckAsync(this);
        using var cancelled = await CancelAsync(employee, half.Id, 1);
        cancelled.EnsureSuccessStatusCode();
        Assert.Equal(LeaveStatus.Cancelled, (await ReadRequestAsync(this, half.Id)).Status);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>
    /// Each Pending period originally cost three weekdays, not the two a new request would cost.
    /// Rebuild a missing balance and restore both reservations through different API transitions.
    /// </summary>
    [Fact]
    public async Task UpgradeAndRefundsKeepOriginalWeekdayCharges()
    {
        Clock.Now = Now;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261219004915_AddLeaveBalances");
        var owner = new User { Email = "employee1@example.test", DisplayName = "Owner", PasswordHash = "" };
        owner.PasswordHash = new PasswordHasher<User>().HashPassword(owner, DemoPassword);
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO users (email,display_name,password_hash,role)
                VALUES ('former@example.test','Reviewer','unused','Manager');
            INSERT INTO leave_types VALUES ('Annual','Annual leave');
            INSERT INTO leave_requests (employee_id,leave_type_code,start_date,end_date,day_part,days_taken,
                status,decided_by_id,decided_at,rejection_reason,created_at,updated_at) VALUES
                (1,'Annual','2027-03-11','2027-03-15','FullDay',3,'Pending',NULL,NULL,NULL,now(),now()),
                (1,'Annual','2027-04-06','2027-04-08','FullDay',3,'Pending',NULL,NULL,NULL,now(),now()),
                (1,'Annual','2027-10-29','2027-10-29','FullDay',1,'Approved',2,now(),NULL,now(),now()),
                (1,'Annual','2027-11-01','2027-11-01','FullDay',1,'Rejected',2,now(),'Prior',now(),now()),
                (1,'Annual','2027-11-02','2027-11-02','FullDay',1,'Cancelled',NULL,NULL,NULL,now(),now());
            INSERT INTO leave_balances (employee_id,leave_type_code,calendar_year,allocated_days,remaining_days)
                VALUES (1,'Annual',2027,22,15);
            """);
        var before = await SnapshotAsync(db);
        using var employee = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        Assert.Equal(before, await SnapshotAsync(db));
        Assert.Equal(1, await db.LeaveBalances.Where(b => b.EmployeeId == 1 && b.CalendarYear == 2027 &&
            b.LeaveTypeCode == "Annual").ExecuteDeleteAsync());
        await using var restart = Factory.WithWebHostBuilder(_ => { });
        using var client = restart.CreateClient();
        Assert.Equal(before, await SnapshotAsync(db));

        using var cancelled = await CancelAsync(employee, 1, 1);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        await BalanceAssertions.CheckAsync(this);
        using var rejected = await DecideAsync(manager, 2, "reject", new { reviewedVersion = 1, reason = "Cover" });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        await BalanceAssertions.CheckAsync(this);
        Assert.Equal(21, await db.LeaveBalances.Where(b => b.EmployeeId == 1 && b.CalendarYear == 2027 &&
            b.LeaveTypeCode == "Annual").Select(b => b.RemainingDays).SingleAsync());
        Assert.Equal(new decimal[] { 3, 3, 1, 1, 1 }, (await ReadDatabaseAsync(this)).Select(r => r.DaysTaken));
    }
}
