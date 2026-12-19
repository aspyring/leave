using System.Data;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

internal static class LeaveBalanceInitialiser
{
    // Run after the account seed and before serving requests. Each employee can
    // safely be checked again if startup stops part-way through the list.
    internal static async Task InitialiseAsync(AppDbContext database, LeaveBalanceService balances,
        LeaveAllocations allocations, CancellationToken token)
    {
        var employees = database.Users.Where(user => user.Role == UserRole.Employee).Select(user => user.Id);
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
            database.ChangeTracker.Clear();
        }
    }
}
