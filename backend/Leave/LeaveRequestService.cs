using System.Data;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

public sealed class LeaveRequestService(AppDbContext database, TimeProvider clock)
{
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Indian/Mauritius");

    internal abstract record CreationResult
    {
        internal sealed record Created(LeaveRequestResponse Request) : CreationResult;
        internal sealed record Invalid(string Field, string Message) : CreationResult;
        internal sealed record Overlap : CreationResult;
        internal sealed record MissingEmployee : CreationResult;
    }

    internal async Task<CreationResult> CreateAsync(long employeeId, string leaveTypeCode,
        DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        if (!await LockEmployeeAsync(employeeId, cancellationToken))
        {
            return new CreationResult.MissingEmployee();
        }

        // PostgreSQL stores timestamps to microsecond precision. Return the same values as a later read.
        var utcNow = clock.GetUtcNow().UtcDateTime;
        var timestamp = utcNow.AddTicks(-(utcNow.Ticks % TimeSpan.TicksPerMicrosecond));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, BusinessTimeZone));

        if (!await database.LeaveTypes.AnyAsync(type => type.Code == leaveTypeCode, cancellationToken))
        {
            return new CreationResult.Invalid("leaveTypeCode", "Select a supported leave type.");
        }

        // Npgsql treats the DateOnly extrema as PostgreSQL infinity sentinels.
        if (start == DateOnly.MinValue || start == DateOnly.MaxValue)
        {
            return new CreationResult.Invalid("startDate", "Enter a finite start date.");
        }
        if (end == DateOnly.MinValue || end == DateOnly.MaxValue)
        {
            return new CreationResult.Invalid("endDate", "Enter a finite end date.");
        }
        if (end < start)
        {
            return new CreationResult.Invalid("endDate", "End date must be on or after start date.");
        }
        if (start < today)
        {
            return new CreationResult.Invalid("startDate", "Start date cannot be before today in Mauritius.");
        }
        if (start.Year != end.Year)
        {
            return new CreationResult.Invalid("endDate", "Start and end dates must be in the same calendar year.");
        }

        var workingDays = LeaveCalculator.CountWorkingDays(start, end);
        if (workingDays == 0)
        {
            return new CreationResult.Invalid("endDate", "Select a range containing at least one working day.");
        }

        // Separate statement after the lock: Read Committed sees submissions committed by the previous holder.
        var overlaps = await OwnRequests(employeeId)
            .Where(request => request.Status == LeaveStatus.Pending || request.Status == LeaveStatus.Approved)
            .AnyAsync(LeaveCalculator.Intersects(start, end), cancellationToken);
        if (overlaps)
        {
            return new CreationResult.Overlap();
        }

        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeCode = leaveTypeCode,
            StartDate = start,
            EndDate = end,
            DayPart = LeaveDayPart.FullDay,
            DaysTaken = workingDays,
            Status = LeaveStatus.Pending,
            Version = 1,
            CreatedAt = timestamp,
            UpdatedAt = timestamp
        };

        database.LeaveRequests.Add(request);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CreationResult.Created(LeaveRequestResponse.From(request));
    }

    // Every leave writer must take this row lock inside its transaction before reading mutable leave state.
    private async Task<bool> LockEmployeeAsync(long employeeId, CancellationToken cancellationToken)
    {
        var ids = await database.Database.SqlQuery<long>($"""
            SELECT id AS "Value"
            FROM users
            WHERE id = {employeeId} AND role = {nameof(UserRole.Employee)}
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        return ids.Count == 1;
    }

    internal Task<bool> IsCurrentManagerAsync(long managerId, CancellationToken cancellationToken) =>
        database.Users.AnyAsync(user => user.Id == managerId && user.Role == UserRole.Manager, cancellationToken);

    private IQueryable<ManagerLeaveRequestResponse> ForReview(long? id = null) =>
        from request in database.LeaveRequests.AsNoTracking()
        join employee in database.Users on request.EmployeeId equals employee.Id
        where request.Status == LeaveStatus.Pending && (id == null || request.Id == id)
        orderby request.CreatedAt, request.Id
        select new ManagerLeaveRequestResponse(request.Id, employee.Id, employee.DisplayName, request.LeaveTypeCode,
            request.StartDate, request.EndDate, request.DayPart.ToString(), request.DaysTaken,
            request.Status.ToString(), request.CreatedAt, request.UpdatedAt, request.Version);

    internal Task<List<ManagerLeaveRequestResponse>> ListPendingAsync(CancellationToken cancellationToken) =>
        ForReview().ToListAsync(cancellationToken);

    internal Task<ManagerLeaveRequestResponse?> GetForManagerAsync(long id, CancellationToken cancellationToken) =>
        ForReview(id).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<LeaveRequestResponse>> ListOwnAsync(long employeeId, CancellationToken cancellationToken)
    {
        var requests = await OwnRequests(employeeId)
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.Id)
            .ToListAsync(cancellationToken);
        return requests.Select(LeaveRequestResponse.From).ToArray();
    }

    public async Task<LeaveRequestResponse?> GetOwnAsync(long employeeId, long id, CancellationToken cancellationToken)
    {
        var request = await OwnRequests(employeeId).SingleOrDefaultAsync(request => request.Id == id, cancellationToken);
        return request is null ? null : LeaveRequestResponse.From(request);
    }

    private IQueryable<LeaveRequest> OwnRequests(long employeeId) =>
        database.LeaveRequests.AsNoTracking().Where(request => request.EmployeeId == employeeId);
}
