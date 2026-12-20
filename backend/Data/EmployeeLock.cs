using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Data;

/// <summary>
/// Provides the common serialisation point for request writers and balance initialisation (README K4).
/// </summary>
internal static class EmployeeLock
{
    // Every leave writer must take this row lock inside its transaction before reading mutable leave state.
    /// <summary>Locks the employee row until the caller's PostgreSQL transaction ends.</summary>
    /// <remarks>
    /// Begin a transaction first. Lock the owner, not the acting manager: even an employee with no requests or
    /// balances has an account row. Only then read mutable state in fresh Read Committed statements. Otherwise
    /// two writers could both see free dates or spend the same days. A cancelled or timed-out wait is not a
    /// business conflict.
    /// </remarks>
    /// <param name="database">The scoped context shared by the operation.</param>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>True if an employee row was locked. Stop the write otherwise.</returns>
    internal static async Task<bool> LockEmployeeAsync(this AppDbContext database, long employeeId, CancellationToken cancellationToken)
    {
        var ids = await database.Database.SqlQuery<long>($"""
            SELECT id AS "Value"
            FROM users
            WHERE id = {employeeId} AND role = {nameof(UserRole.Employee)}
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        return ids.Count == 1;
    }
}
