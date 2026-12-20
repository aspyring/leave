using System.Data;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

/// <summary>
/// Reconciles the table created by the balance migration with request history before serving traffic
/// (README D50-D52).
/// </summary>
internal static class LeaveBalanceInitialiser
{
    // Run after the account seed and before serving requests. Each employee can
    // safely be checked again if startup stops part-way through the list.
    /// <summary>
    /// Validates ownership and policy coverage, then fills gaps without resetting existing allowances.
    /// </summary>
    /// <remarks>
    /// A failure rolls back the current employee only. Earlier commits remain valid on restart. The owner lock
    /// also coordinates another starting host or a live writer. This work is separate from the migration lock.
    /// </remarks>
    /// <param name="database">The scoped context shared by the operation.</param>
    /// <param name="balances">The balance service using the same database context.</param>
    /// <param name="allocations">The years to check even where there is no history.</param>
    /// <param name="token">Signals host shutdown during database work.</param>
    /// <returns>A task completing after all employee transactions commit.</returns>
    /// <exception cref="BalanceConflict">Unsupported history, excess usage or inconsistent totals require review.</exception>
    internal static async Task InitialiseAsync(AppDbContext database, LeaveBalanceService balances,
        LeaveAllocations allocations, CancellationToken token)
    {
        var employees = database.Users.Where(user => user.Role == UserRole.Employee).Select(user => user.Id);
        // Foreign keys guarantee that the account exists, not that it still has the Employee role. Check both
        // tables before limiting the work list to employees.
        if (await database.LeaveRequests.AnyAsync(r => !employees.Contains(r.EmployeeId), token) ||
            await database.LeaveBalances.AnyAsync(b => !employees.Contains(b.EmployeeId), token))
            throw new InvalidOperationException("A leave record has a non-employee owner.");

        foreach (var id in await employees.Order().ToListAsync(token))
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            if (!await database.LockEmployeeAsync(id, token))
                throw new InvalidOperationException("Employee changed during balance initialisation.");

            // Check terminal history too. No request outside the assessment policy
            // should silently disappear from the upgrade checks.
            var keys = database.LeaveRequests.Where(r => r.EmployeeId == id)
                .Select(r => new { Type = r.LeaveTypeCode, Year = r.StartDate.Year })
                .Union(database.LeaveBalances.Where(b => b.EmployeeId == id)
                    .Select(b => new { Type = b.LeaveTypeCode, Year = b.CalendarYear }));
            foreach (var key in await keys.ToListAsync(token))
            {
                var knownType = LeaveAllocations.Types.Contains(key.Type);
                if (!knownType || !balances.Supports(key.Year))
                    throw new BalanceConflict("unsupported request or allocation", id, knownType ? key.Type : "unknown", key.Year);
            }

            foreach (var year in allocations.Years)
            foreach (var type in LeaveAllocations.Types)
                await balances.LoadAsync(id, type, year, token);

            await database.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            // Avoid retaining tracked balances from completed transactions throughout the employee list.
            database.ChangeTracker.Clear();
        }
    }
}
