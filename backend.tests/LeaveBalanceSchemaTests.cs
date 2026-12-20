using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Leave.Api.Tests;

/// <summary>Bypasses API validation with direct SQL to test PostgreSQL constraints independently.</summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class LeaveBalanceSchemaTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>
    /// Requires a check violation for invalid bounds, unsupported precision, non-finite amounts or year zero.
    /// </summary>
    /// <param name="allocated">The allowance cast to a database numeric value.</param>
    /// <param name="remaining">The remainder cast in PostgreSQL to exercise its special values.</param>
    /// <param name="year">The year tested independently of the API year policy.</param>
    [Theory]
    [InlineData("22", "-0.5", 2025)]
    [InlineData("22", "23", 2025)]
    [InlineData("NaN", "0", 2025)]
    [InlineData("22", "NaN", 2025)]
    [InlineData("22.1", "1", 2025)]
    [InlineData("22", "1.2", 2025)]
    [InlineData("22", "1", 0)]
    public async Task RejectsInvalidValues(string allocated, string remaining, int year)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO leave_balances (employee_id, leave_type_code, calendar_year, allocated_days, remaining_days)
            SELECT id, 'Annual', {year}, {allocated}::numeric, {remaining}::numeric
            FROM users WHERE email = 'employee1@example.test'
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    /// <summary>
    /// Uses an unseeded year inside an uncommitted transaction to distinguish valid storage precision from a
    /// duplicate composite key. This does not enable half-day submissions.
    /// </summary>
    [Fact]
    public async Task AcceptsHalfDayPrecisionButNotDuplicateAllocations()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        const string insert = """
            INSERT INTO leave_balances (employee_id, leave_type_code, calendar_year, allocated_days, remaining_days)
            SELECT id, 'Annual', 2025, 22, 0.5 FROM users WHERE email = 'employee1@example.test'
            """;
        Assert.Equal(1, await db.Database.ExecuteSqlRawAsync(insert));
        Assert.Equal(0.5m, (await db.LeaveBalances.SingleAsync(row => row.CalendarYear == 2025)).RemainingDays);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(insert));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
    }
}
