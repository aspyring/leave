using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

// Only the test host substitutes a different set of years for the finite-date boundary.
/// <summary>
/// Defines an assessment policy, not a statutory entitlement calculation. Each year is independent.
/// </summary>
/// <param name="years">The host-provided policy years, not a rolling window.</param>
public sealed class LeaveAllocations(params int[] years)
{
    /// <summary>The years available for new requests and reconciliation, normally 2026 and 2027.</summary>
    public IReadOnlyList<int> Years { get; } = Array.AsReadOnly(years);
    /// <summary>The complete category set in the order expected by balance reads.</summary>
    internal static readonly string[] Types = ["Annual", "Sick"];

    // No historical exceptions are authorised. Any future approved exception must be
    // keyed by employee, type and year here, not inferred from an unexpected stored value.
    /// <summary>Selects the allowance for one entitlement, currently independent of employee and year.</summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="type">The allocation code, Annual or Sick.</param>
    /// <param name="year">The calendar year in which the leave starts.</param>
    /// <returns>22 Annual days or 15 Sick days, with no carry-over.</returns>
    /// <exception cref="InvalidOperationException">The type has no allocation policy.</exception>
    internal static decimal Days(long employeeId, string type, int year) => type switch
    {
        "Annual" => 22m,
        "Sick" => 15m,
        _ => throw new InvalidOperationException("Unknown leave allocation type.")
    };
}

/// <summary>
/// Identifies an entitlement requiring investigation rather than automatic correction. Keep these
/// operational details out of client errors.
/// </summary>
/// <param name="problem">The reconciliation failure category.</param>
/// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
/// <param name="type">The allocation code, Annual or Sick.</param>
/// <param name="year">The calendar year in which the leave starts.</param>
internal sealed class BalanceConflict(string problem, long employeeId, string type, int year)
    : Exception($"Balance reconciliation failed: {problem} (employee {employeeId}, type {type}, year {year}).");

/// <summary>
/// Checks and stages yearly balances on the request writer's context. It never saves or commits (README
/// D44).
/// </summary>
/// <remarks>
/// Remaining days equal the allowance less persisted Pending and Approved durations. Never recalculate
/// history from today's calendar. Writers must hold the employee lock before reading usage and apply
/// exactly one change before saving the request and balance together.
/// </remarks>
/// <param name="database">The scoped context shared by the operation.</param>
/// <param name="allocations">The policy shared by startup and request processing.</param>
public sealed class LeaveBalanceService(AppDbContext database, LeaveAllocations allocations)
{
    /// <summary>The validation message for dates outside the assessment years.</summary>
    internal const string UnsupportedYear = "Leave is only allocated for 2026 and 2027.";
    /// <summary>Checks the year against policy rather than the current clock.</summary>
    /// <param name="year">The calendar year in which the leave starts.</param>
    /// <returns>True when the year can be allocated.</returns>
    internal bool Supports(int year) => allocations.Years.Contains(year);

    /// <summary>Checks a supported year's stored totals without repairing state on a read.</summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="year">The calendar year in which the leave starts.</param>
    /// <param name="token">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Both categories in code order, or null if the subject is not an employee.</returns>
    /// <exception cref="InvalidOperationException">The complete, consistent pair cannot be returned.</exception>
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
    /// <summary>Reconciles one locked entitlement before the caller changes the request.</summary>
    /// <remarks>
    /// Call <see cref="EmployeeLock.LockEmployeeAsync"/> first. An open transaction alone does not prove the
    /// caller acquired the lock. A missing row can be reconstructed. If consumption exceeds policy or the
    /// totals disagree, preserve the evidence rather than clamping or overwriting it.
    /// </remarks>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="type">The allocation code, Annual or Sick.</param>
    /// <param name="year">The calendar year in which the leave starts.</param>
    /// <param name="token">Signals cancellation of the asynchronous database work.</param>
    /// <returns>A tracked row, newly staged from active usage if missing.</returns>
    /// <exception cref="BalanceConflict">Active usage exceeds policy or stored values disagree with history.</exception>
    /// <exception cref="InvalidOperationException">There is no transaction or the key is unsupported.</exception>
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

    /// <summary>Attempts to charge a validated submission before adding the new request.</summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="type">The allocation code, Annual or Sick.</param>
    /// <param name="year">The calendar year in which the leave starts.</param>
    /// <param name="days">The positive working-day count calculated by the server.</param>
    /// <param name="token">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Null on success, otherwise an explanation with requested and available days. Do not commit on refusal.</returns>
    internal async Task<string?> ReserveAsync(long employeeId, string type, int year, decimal days, CancellationToken token)
    {
        var balance = await LoadAsync(employeeId, type, year, token);
        if (days > balance.RemainingDays)
        {
            // Keep fractional amounts and singular wording consistent regardless of the server locale.
            static string Duration(decimal value) =>
                FormattableString.Invariant($"{value:0.#} {(value == 1 ? "day" : "days")}");
            return $"Insufficient {type.ToLowerInvariant()} leave for {year}. Requested: {Duration(days)}. Available: {Duration(balance.RemainingDays)}.";
        }

        balance.RemainingDays -= days;
        return null;
    }

    /// <summary>Accounts for a validated transition from Pending using the original stored duration.</summary>
    /// <remarks>
    /// The caller checks status and reviewed version under lock to prevent a second refund. Approval keeps the
    /// reservation. Rejection and cancellation release it in the original type and year.
    /// </remarks>
    /// <param name="request">The Pending request before the status change.</param>
    /// <param name="outcome">Approval, rejection or owner cancellation.</param>
    /// <param name="token">Signals cancellation of the asynchronous database work.</param>
    /// <returns>A task completing when the charge has been checked or the restoration staged.</returns>
    /// <exception cref="InvalidOperationException">The transition is unsupported or would exceed the allocation.</exception>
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
