namespace Leave.Api.Data;

/// <summary>
/// Stores one entitlement per employee, type and year (README D40). Remaining days must equal allocated
/// days less the saved durations of Pending and Approved requests for that key.
/// </summary>
public sealed class LeaveBalance
{
    /// <summary>The employee whose row serialises changes to this entitlement.</summary>
    public long EmployeeId { get; init; }
    /// <summary>The reference to the leave category. Categories cannot borrow from one another.</summary>
    public required string LeaveTypeCode { get; init; }
    /// <summary>The year of the requested dates, not necessarily the year of submission.</summary>
    public int CalendarYear { get; init; }
    /// <summary>The original allowance against which reconciliation checks the stored remainder.</summary>
    public decimal AllocatedDays { get; init; }
    /// <summary>The days still available after reservations, including those awaiting review.</summary>
    public decimal RemainingDays { get; set; }
}
