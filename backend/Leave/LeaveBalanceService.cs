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
            return FormattableString.Invariant($"Insufficient {type.ToLowerInvariant()} leave for {year}. Requested: {days:0.#} days. Available: {balance.RemainingDays:0.#} days.");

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
