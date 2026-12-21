using System.Data;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

/// <summary>
/// Owns leave transactions for both roles. Each write locks the owner before checking mutable state and
/// commits the request and its balance together (README D42 and D44).
/// </summary>
/// <remarks>
/// Use a fresh scope per operation. Disposing an uncommitted transaction rolls back database changes, not
/// tracked objects. Do not reuse a failed scope or automatically replay a write after a transport failure.
/// </remarks>
/// <param name="database">The scoped context shared by the operation.</param>
/// <param name="clock">The source of UTC instants.</param>
/// <param name="balances">The balance service using the same database context.</param>
public sealed class LeaveRequestService(AppDbContext database, TimeProvider clock, LeaveBalanceService balances)
{
    /// <summary>Defines the local midnight at which a proposed start date becomes past leave.</summary>
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Indian/Mauritius");

    /// <summary>Distinguishes committed creation from expected validation, overlap and account failures.</summary>
    internal abstract record CreationResult
    {
        /// <summary>Confirms that the reservation and request committed together.</summary>
        /// <param name="Request">The snapshot returned after commit.</param>
        internal sealed record Created(LeaveRequestResponse Request) : CreationResult;
        /// <summary>Identifies a correctable form error, including insufficient allowance.</summary>
        /// <param name="Field">The input to associate with the error.</param>
        /// <param name="Message">The validation explanation suitable for the employee.</param>
        internal sealed record Invalid(string Field, string Message) : CreationResult;
        /// <summary>Indicates a clash with existing Pending or Approved dates, regardless of category.</summary>
        internal sealed record Overlap : CreationResult;
        /// <summary>Indicates that the subject no longer identifies an employee to lock.</summary>
        internal sealed record MissingEmployee : CreationResult;
    }

    /// <summary>Reads and verifies the shared reference data in a single statement before using any date.</summary>
    /// <param name="year">An already validated allocation year.</param>
    /// <param name="token">Cancels the database read.</param>
    /// <returns>The requested calendar in date order, from the same snapshot that passed validation.</returns>
    /// <exception cref="HolidayConflict">The calendar is incomplete, altered or contains an unexpected date.</exception>
    internal async Task<PublicHoliday[]> ReadHolidaysAsync(int year, CancellationToken token)
    {
        // All 31 rows are small enough to check together. A range-only query cannot distinguish
        // an ordinary working day from a missing holiday. The primary key guarantees unique dates.
        var rows = await database.PublicHolidays.AsNoTracking().OrderBy(h => h.HolidayDate).ToArrayAsync(token);
        var expected = PublicHolidaySeed.Calendar;
        if (rows.Length != expected.Count ||
            rows.Any(h => !expected.TryGetValue(h.HolidayDate, out var name) || h.Name != name))
            throw new HolidayConflict();

        return rows.Where(h => h.HolidayDate.Year == year).ToArray();
    }

    /// <summary>Validates the requested period under the employee lock and reserves only working days.</summary>
    /// <remarks>
    /// Determine today after any lock wait. Check date validity before counting days, then check inclusive
    /// overlap before availability. The server supplies all lifecycle fields.
    /// </remarks>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="leaveTypeCode">The submitted category to check against reference data.</param>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <param name="dayPart">The submitted period or the contract default for an omitted field.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The committed snapshot or a specific refusal that leaves no new reservation.</returns>
    internal async Task<CreationResult> CreateAsync(long employeeId, string leaveTypeCode,
        DateOnly start, DateOnly end, string? dayPart, CancellationToken cancellationToken)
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

        // Reject unsupported years before zero-day and overlap checks: there is no calendar to use.
        if (!balances.Supports(start.Year))
            return new CreationResult.Invalid("startDate", LeaveBalanceService.UnsupportedYear);

        // Exact wire values only: enum parsing would also accept numbers and comma-separated names.
        LeaveDayPart? period = dayPart switch
        {
            "FullDay" => LeaveDayPart.FullDay,
            "Morning" => LeaveDayPart.Morning,
            "Afternoon" => LeaveDayPart.Afternoon,
            _ => null
        };
        if (period is null)
            return new CreationResult.Invalid("dayPart", "Choose FullDay, Morning or Afternoon.");
        if (period != LeaveDayPart.FullDay && start != end)
            return new CreationResult.Invalid("endDate", "A half day must start and end on the same date.");

        var holidays = await ReadHolidaysAsync(start.Year, cancellationToken);
        var workingDays = LeaveCalculator.Duration(start, end, period.Value, holidays.Select(h => h.HolidayDate));
        if (workingDays == 0)
        {
            return new CreationResult.Invalid("endDate", "Select a range containing at least one working day.");
        }

        // Separate statement after the lock: Read Committed sees submissions committed by the previous holder.
        var overlaps = await OwnRequests(employeeId)
            .Where(request => request.Status == LeaveStatus.Pending || request.Status == LeaveStatus.Approved)
            .AnyAsync(LeaveCalculator.Intersects(start, end, period.Value), cancellationToken);
        if (overlaps)
        {
            return new CreationResult.Overlap();
        }

        var failure = await balances.ReserveAsync(employeeId, leaveTypeCode, start.Year, workingDays, cancellationToken);
        if (failure is not null)
            return new CreationResult.Invalid("leaveTypeCode", failure);

        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeCode = leaveTypeCode,
            StartDate = start,
            EndDate = end,
            DayPart = period.Value,
            DaysTaken = workingDays,
            Status = LeaveStatus.Pending,
            Version = 1,
            CreatedAt = timestamp,
            UpdatedAt = timestamp
        };

        // Save both tracked rows before committing. A generated identifier alone is not evidence of a committed
        // request.
        database.LeaveRequests.Add(request);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CreationResult.Created(LeaveRequestResponse.From(request));
    }

    /// <summary>Aligns server audit instants with database precision.</summary>
    /// <returns>UTC time truncated to whole microseconds.</returns>
    private DateTime UtcTimestamp()
    {
        // Match PostgreSQL microsecond precision so a later read returns the same value.
        var now = clock.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    /// <summary>Checks that the signed role still matches a manager account.</summary>
    /// <param name="managerId">The manager identifier from the authenticated subject.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>True only for a current manager.</returns>
    internal Task<bool> IsCurrentManagerAsync(long managerId, CancellationToken cancellationToken) =>
        database.Users.AnyAsync(user => user.Id == managerId && user.Role == UserRole.Manager, cancellationToken);

    /// <summary>Reads all managers' decisions without treating cancellation as a decision.</summary>
    /// <param name="token">Signals cancellation of the database query.</param>
    /// <returns>Saved outcomes in descending decision order, with higher IDs first for ties.</returns>
    internal Task<List<ManagerDecisionResponse>> ListHistoryAsync(CancellationToken token) =>
        (from request in database.LeaveRequests.AsNoTracking()
         join employee in database.Users on request.EmployeeId equals employee.Id
         join manager in database.Users on request.DecidedById equals manager.Id
         where request.Status == LeaveStatus.Approved || request.Status == LeaveStatus.Rejected
         orderby request.DecidedAt descending, request.Id descending
         select new ManagerDecisionResponse(employee.Id, employee.DisplayName, manager.DisplayName,
             LeaveRequestResponse.From(request))).ToListAsync(token);

    /// <summary>Builds the shared Pending request queue without tracking entities for later decisions.</summary>
    /// <param name="id">The request key, or null for the whole queue where supported.</param>
    /// <returns>An oldest-first query with the key breaking timestamp ties.</returns>
    private IQueryable<ManagerLeaveRequestResponse> ForReview(long? id = null) =>
        from request in database.LeaveRequests.AsNoTracking()
        join employee in database.Users on request.EmployeeId equals employee.Id
        where request.Status == LeaveStatus.Pending && (id == null || request.Id == id)
        orderby request.CreatedAt, request.Id
        select new ManagerLeaveRequestResponse(request.Id, employee.Id, employee.DisplayName, request.LeaveTypeCode,
            request.StartDate, request.EndDate, request.DayPart.ToString(), request.DaysTaken,
            request.Status.ToString(), request.CreatedAt, request.UpdatedAt, request.Version);

    /// <summary>Reads the shared queue after the controller checks the manager account.</summary>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Pending snapshots across all employees.</returns>
    internal Task<List<ManagerLeaveRequestResponse>> ListPendingAsync(CancellationToken cancellationToken) =>
        ForReview().ToListAsync(cancellationToken);

    /// <summary>Retrieves a fresh review snapshot rather than relying on an earlier queue entry.</summary>
    /// <param name="id">The request key.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The Pending request or null if absent or no longer open for review.</returns>
    internal Task<ManagerLeaveRequestResponse?> GetForManagerAsync(long id, CancellationToken cancellationToken) =>
        ForReview(id).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Restricts manager actions to Approve and Reject. Cancellation belongs to the employee.</summary>
    internal enum Decision
    {
        /// <summary>Accept the reviewed request without deducting the reserved days again.</summary>
        Approve,
        /// <summary>Decline with an explanation and release the original reservation.</summary>
        Reject
    }

    /// <summary>Separates decision outcomes from their HTTP representations.</summary>
    internal abstract record DecisionResult
    {
        /// <summary>Confirms the saved outcome, including manager metadata.</summary>
        /// <param name="Request">The snapshot returned after commit.</param>
        internal sealed record Decided(LeaveRequestResponse Request) : DecisionResult;
        /// <summary>Indicates a missing, blank or null-character-containing rejection explanation.</summary>
        internal sealed record InvalidReason : DecisionResult;
        /// <summary>Signals that the signed manager identity cannot be confirmed.</summary>
        internal sealed record InvalidManager : DecisionResult;
        /// <summary>Indicates that the target request could not be found.</summary>
        internal sealed record NotFound : DecisionResult;
        /// <summary>Requires a fresh review because the original snapshot is no longer actionable.</summary>
        internal sealed record Conflict : DecisionResult;
    }

    /// <summary>Decides exactly the Pending revision the manager reviewed (README K5).</summary>
    /// <remarks>
    /// Validate rejection text before taking locks. Recheck the manager and request after acquiring the owner's
    /// lock. Apply the balance effect while the saved row still represents a reservation.
    /// </remarks>
    /// <param name="managerId">The manager identifier from the authenticated subject.</param>
    /// <param name="id">The request key.</param>
    /// <param name="reviewedVersion">The version seen when the caller reviewed the request.</param>
    /// <param name="decision">The action selected by the manager endpoint.</param>
    /// <param name="reason">The employee-facing explanation required for rejection.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>A committed decision or a refusal without a committed transition.</returns>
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
        // Reconcile against the old Pending state first. Approval retains the charge, whereas rejection releases
        // it.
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

    /// <summary>Distinguishes owner cancellation from manager decisions and storage failures.</summary>
    internal abstract record CancellationResult
    {
        /// <summary>Confirms the saved history entry and release of the reservation.</summary>
        /// <param name="Request">The snapshot returned after commit.</param>
        internal sealed record Cancelled(LeaveRequestResponse Request) : CancellationResult;
        /// <summary>Indicates that the authenticated employee could not be locked.</summary>
        internal sealed record MissingEmployee : CancellationResult;
        /// <summary>Conceals the distinction between an absent request and another employee's request.</summary>
        internal sealed record NotFound : CancellationResult;
        /// <summary>Indicates that the reviewed revision is stale or the request is no longer Pending.</summary>
        internal sealed record Conflict : CancellationResult;
    }

    /// <summary>
    /// Cancels only the owner's reviewed Pending request revision. The row remains in history without a manager
    /// decision.
    /// </summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="id">The request key.</param>
    /// <param name="reviewedVersion">The version seen when the caller reviewed the request.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The committed cancellation or the reason the transition was refused.</returns>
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

    /// <summary>
    /// Advances the concurrency token and saves both tracked changes without committing the caller's
    /// transaction.
    /// </summary>
    /// <remarks>
    /// The original <see cref="LeaveRequest.Version"/> participates in the update predicate. A zero-row update
    /// alone does not prove a stale review: recheck persisted state without using the modified tracked
    /// instance.
    /// </remarks>
    /// <param name="request">The tracked request with its new outcome already staged.</param>
    /// <param name="reviewedVersion">The version seen when the caller reviewed the request.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>False for a lost revision or state, true for a successful save.</returns>
    /// <exception cref="DbUpdateConcurrencyException">The failure cannot be attributed to a changed request.</exception>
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

    /// <summary>Reads personal history across all states, including cancellation.</summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Snapshots ordered newest first, with higher identifiers first for equal timestamps.</returns>
    public async Task<IReadOnlyList<LeaveRequestResponse>> ListOwnAsync(long employeeId, CancellationToken cancellationToken)
    {
        var requests = await OwnRequests(employeeId)
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.Id)
            .ToListAsync(cancellationToken);
        return requests.Select(LeaveRequestResponse.From).ToArray();
    }

    /// <summary>Looks up a request within the caller's history, not by a globally visible key alone.</summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <param name="id">The request key.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The owned snapshot or null for both missing and foreign requests.</returns>
    public async Task<LeaveRequestResponse?> GetOwnAsync(long employeeId, long id, CancellationToken cancellationToken)
    {
        var request = await OwnRequests(employeeId).SingleOrDefaultAsync(request => request.Id == id, cancellationToken);
        return request is null ? null : LeaveRequestResponse.From(request);
    }

    /// <summary>Applies the ownership boundary before composing further filters.</summary>
    /// <param name="employeeId">The account identifier of the employee who owns the leave.</param>
    /// <returns>An untracked query so reads reflect storage rather than locally staged changes.</returns>
    private IQueryable<LeaveRequest> OwnRequests(long employeeId) =>
        database.LeaveRequests.AsNoTracking().Where(request => request.EmployeeId == employeeId);
}
