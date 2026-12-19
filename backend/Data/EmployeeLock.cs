using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Data;

internal static class EmployeeLock
{
    // Every leave writer must take this row lock inside its transaction before reading mutable leave state.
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
