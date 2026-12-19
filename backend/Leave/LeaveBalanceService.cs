using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

// Only the test host substitutes a different set of years for the finite-date boundary.
public sealed class LeaveAllocations(params int[] years)
{
    public IReadOnlyList<int> Years { get; } = Array.AsReadOnly(years);
    internal static readonly string[] Types = ["Annual", "Sick"];

    // No historical exceptions are authorised. Any future approved exception must be
    // keyed by employee, type and year here, not inferred from an unexpected stored value.
    internal static decimal Days(long employeeId, string type, int year) => type switch
    {
        "Annual" => 22m,
        "Sick" => 15m,
        _ => throw new InvalidOperationException("Unknown leave allocation type.")
    };
}

internal sealed class BalanceConflict(string problem, long employeeId, string type, int year)
    : Exception($"Balance reconciliation failed: {problem} (employee {employeeId}, type {type}, year {year}).");

public sealed class LeaveBalanceService(AppDbContext database, LeaveAllocations allocations)
{
    internal const string UnsupportedYear = "Leave is only allocated for 2026 and 2027.";
    internal bool Supports(int year) => allocations.Years.Contains(year);

    internal async Task<LeaveBalanceResponse[]?> GetOwnBalancesAsync(long employeeId, int year, CancellationToken token)
    {
        if (!await database.Users.AnyAsync(u => u.Id == employeeId && u.Role == UserRole.Employee, token))
            return null;

        // A single statement sees balances and consumption from the same committed snapshot.
        var rows = await database.LeaveBalances.AsNoTracking()
            .Where(b => b.EmployeeId == employeeId && b.CalendarYear == year)
            .OrderBy(b => b.LeaveTypeCode)
            .Select(b => new
            {
                Balance = b,
                Used = database.LeaveRequests.Where(r => r.EmployeeId == employeeId && r.StartDate.Year == year &&
                    r.LeaveTypeCode == b.LeaveTypeCode && (r.Status == LeaveStatus.Pending || r.Status == LeaveStatus.Approved))
                    .Sum(r => r.DaysTaken)
            }).ToListAsync(token);
        if (!rows.Select(r => r.Balance.LeaveTypeCode).SequenceEqual(LeaveAllocations.Types) ||
            rows.Any(r => r.Balance.AllocatedDays != LeaveAllocations.Days(employeeId, r.Balance.LeaveTypeCode, year) ||
                r.Balance.RemainingDays != r.Balance.AllocatedDays - r.Used))
            throw new InvalidOperationException("Missing or inconsistent leave balances.");

        return rows.Select(r => new LeaveBalanceResponse(r.Balance.LeaveTypeCode, year,
            r.Balance.AllocatedDays, r.Balance.RemainingDays)).ToArray();
    }

    // The caller owns the employee lock and transaction. Read consumption before
    // staging the current transition so that a missing row includes its reservation.
    internal async Task<LeaveBalance> LoadAsync(long employeeId, string type, int year, CancellationToken token)
    {
        if (database.Database.CurrentTransaction is null || !Supports(year))
            throw new InvalidOperationException("A locked, supported allocation is required.");

        var allocated = LeaveAllocations.Days(employeeId, type, year);
        var consumed = await database.LeaveRequests
            .Where(r => r.EmployeeId == employeeId && r.LeaveTypeCode == type && r.StartDate.Year == year
                && (r.Status == LeaveStatus.Pending || r.Status == LeaveStatus.Approved))
            .SumAsync(r => r.DaysTaken, token);
        if (consumed > allocated)
            throw new BalanceConflict("active requests exceed the allocation", employeeId, type, year);

        var remaining = allocated - consumed;
        var balance = await database.LeaveBalances.SingleOrDefaultAsync(b => b.EmployeeId == employeeId
            && b.LeaveTypeCode == type && b.CalendarYear == year, token);
        if (balance is null)
        {
            balance = new LeaveBalance
            {
                EmployeeId = employeeId, LeaveTypeCode = type, CalendarYear = year,
                AllocatedDays = allocated, RemainingDays = remaining
            };
            database.LeaveBalances.Add(balance);
        }
        else if (balance.AllocatedDays != allocated || balance.RemainingDays != remaining)
        {
            throw new BalanceConflict("stored values do not match allocation and usage", employeeId, type, year);
        }
        return balance;
    }

    internal async Task<string?> ReserveAsync(long employeeId, string type, int year, decimal days, CancellationToken token)
    {
        var balance = await LoadAsync(employeeId, type, year, token);
        if (days > balance.RemainingDays)
        {
            static string Duration(decimal value) =>
                FormattableString.Invariant($"{value:0.#} {(value == 1 ? "day" : "days")}");
            return $"Insufficient {type.ToLowerInvariant()} leave for {year}. Requested: {Duration(days)}. Available: {Duration(balance.RemainingDays)}.";
        }

        balance.RemainingDays -= days;
        return null;
    }

    internal async Task ApplyOutcomeAsync(LeaveRequest request, LeaveStatus outcome, CancellationToken token)
    {
        var balance = await LoadAsync(request.EmployeeId, request.LeaveTypeCode, request.StartDate.Year, token);
        if (outcome == LeaveStatus.Approved) return; // Pending already consumed these days.
        if (outcome is not (LeaveStatus.Rejected or LeaveStatus.Cancelled) ||
            balance.RemainingDays + request.DaysTaken > balance.AllocatedDays)
            throw new InvalidOperationException("Invalid balance restoration.");

        balance.RemainingDays += request.DaysTaken;
    }
}
