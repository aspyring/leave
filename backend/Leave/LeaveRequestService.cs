using System.Data;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

public sealed class LeaveRequestService(AppDbContext database, TimeProvider clock, LeaveBalanceService balances)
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
        if (!await database.LockEmployeeAsync(employeeId, cancellationToken))
        {
            return new CreationResult.MissingEmployee();
        }

        var timestamp = UtcTimestamp();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(timestamp, BusinessTimeZone));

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

        if (!balances.Supports(start.Year))
            return new CreationResult.Invalid("startDate", LeaveBalanceService.UnsupportedYear);
        var failure = await balances.ReserveAsync(employeeId, leaveTypeCode, start.Year, workingDays, cancellationToken);
        if (failure is not null)
            return new CreationResult.Invalid("leaveTypeCode", failure);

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

    private DateTime UtcTimestamp()
    {
        // Match PostgreSQL microsecond precision so a later read returns the same value.
        var now = clock.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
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

    internal enum Decision { Approve, Reject }

    internal abstract record DecisionResult
    {
        internal sealed record Decided(LeaveRequestResponse Request) : DecisionResult;
        internal sealed record InvalidReason : DecisionResult;
        internal sealed record InvalidManager : DecisionResult;
        internal sealed record NotFound : DecisionResult;
        internal sealed record Conflict : DecisionResult;
    }

    internal async Task<DecisionResult> DecideAsync(long managerId, long id, int reviewedVersion,
        Decision decision, string? reason, CancellationToken cancellationToken)
    {
        if (decision == Decision.Reject && (string.IsNullOrWhiteSpace(reason) || reason.Contains('\0')))
        {
            return new DecisionResult.InvalidReason();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        // Discover only the lock target. Do not track a request or use a pre-lock status/version.
        var owner = await database.LeaveRequests.Where(row => row.Id == id)
            .Select(row => (long?)row.EmployeeId).SingleOrDefaultAsync(cancellationToken);
        if (owner is null)
        {
            return await IsCurrentManagerAsync(managerId, cancellationToken)
                ? new DecisionResult.NotFound() : new DecisionResult.InvalidManager();
        }
        if (!await database.LockEmployeeAsync(owner.Value, cancellationToken))
        {
            throw new InvalidOperationException("The request owner is not an active employee.");
        }
        if (!await IsCurrentManagerAsync(managerId, cancellationToken))
        {
            return new DecisionResult.InvalidManager();
        }

        // First tracked read in this request scope, in a new Read Committed statement after the wait.
        var request = await database.LeaveRequests.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (request is null)
        {
            return new DecisionResult.NotFound();
        }
        if (request.EmployeeId != owner || request.Status != LeaveStatus.Pending || request.Version != reviewedVersion)
        {
            return new DecisionResult.Conflict();
        }

        var outcome = decision switch
        {
            Decision.Approve => LeaveStatus.Approved,
            Decision.Reject => LeaveStatus.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(decision))
        };
        await balances.ApplyOutcomeAsync(request, outcome, cancellationToken);
        request.Status = outcome;
        request.RejectionReason = decision == Decision.Reject ? reason!.Trim() : null;
        request.DecidedById = managerId;
        request.UpdatedAt = UtcTimestamp();
        request.DecidedAt = request.UpdatedAt;
        if (!await TrySaveTransitionAsync(request, reviewedVersion, cancellationToken))
        {
            return new DecisionResult.Conflict();
        }

        await transaction.CommitAsync(cancellationToken);
        return new DecisionResult.Decided(LeaveRequestResponse.From(request));
    }

    internal abstract record CancellationResult
    {
        internal sealed record Cancelled(LeaveRequestResponse Request) : CancellationResult;
        internal sealed record MissingEmployee : CancellationResult;
        internal sealed record NotFound : CancellationResult;
        internal sealed record Conflict : CancellationResult;
    }

    internal async Task<CancellationResult> CancelAsync(long employeeId, long id, int reviewedVersion,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        if (!await database.LockEmployeeAsync(employeeId, cancellationToken))
        {
            return new CancellationResult.MissingEmployee();
        }

        // First tracked read in this scope, after waiting for any submission or manager decision.
        var request = await database.LeaveRequests.SingleOrDefaultAsync(
            row => row.EmployeeId == employeeId && row.Id == id, cancellationToken);
        if (request is null)
        {
            return new CancellationResult.NotFound();
        }
        if (request.Status != LeaveStatus.Pending || request.Version != reviewedVersion)
        {
            return new CancellationResult.Conflict();
        }

        // Pending and Cancelled share the same null decision metadata.
        await balances.ApplyOutcomeAsync(request, LeaveStatus.Cancelled, cancellationToken);
        request.Status = LeaveStatus.Cancelled;
        request.UpdatedAt = UtcTimestamp();
        if (!await TrySaveTransitionAsync(request, reviewedVersion, cancellationToken))
        {
            return new CancellationResult.Conflict();
        }

        await transaction.CommitAsync(cancellationToken);
        return new CancellationResult.Cancelled(LeaveRequestResponse.From(request));
    }

    private async Task<bool> TrySaveTransitionAsync(LeaveRequest request, int reviewedVersion,
        CancellationToken cancellationToken)
    {
        request.Version = checked(request.Version + 1);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException error) when (error.Entries.Count == 1 && error.Entries[0].Entity == request)
        {
            // A suppressed update can also affect zero rows. Only a real change is a conflict.
            if (await OwnRequests(request.EmployeeId).AnyAsync(row => row.Id == request.Id
                && row.Version == reviewedVersion && row.Status == LeaveStatus.Pending, cancellationToken))
            {
                throw;
            }
            return false;
        }
        return true;
    }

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
