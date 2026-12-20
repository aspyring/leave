namespace Leave.Api.Data;

/// <summary>
/// Pending reserves dates and days. Approved retains both. Rejected and Cancelled release both. Only
/// Pending can change state.
/// </summary>
public enum LeaveStatus
{
    /// <summary>The request awaits review and already reserves dates and days.</summary>
    Pending,
    /// <summary>The manager accepted the request. The original charge remains in place.</summary>
    Approved,
    /// <summary>The manager declined the request with an explanation. The original charge is released.</summary>
    Rejected,
    /// <summary>The owner withdrew the request before a decision. The charge is released without manager metadata.</summary>
    Cancelled
}

/// <summary>
/// The schema recognises Morning and Afternoon for a single date, but submissions currently use FullDay
/// only.
/// </summary>
public enum LeaveDayPart
{
    /// <summary>The entire working day is charged for each weekday in the range.</summary>
    FullDay,
    /// <summary>The schema can represent a morning half-day, but submission does not offer it.</summary>
    Morning,
    /// <summary>The schema can represent an afternoon half-day, but submission does not offer it.</summary>
    Afternoon
}

/// <summary>
/// Persists the original leave period and its current outcome. A terminal transition updates this row
/// rather than removing it from employee history.
/// </summary>
public sealed class LeaveRequest
{
    /// <summary>The generated key used in detail and transition routes.</summary>
    public long Id { get; set; }
    /// <summary>The owning account, derived from the authenticated employee rather than the form.</summary>
    public long EmployeeId { get; set; }
    /// <summary>The category charged for the entire date range.</summary>
    public required string LeaveTypeCode { get; set; }
    /// <summary>The first inclusive date, which also determines the allocation year.</summary>
    public DateOnly StartDate { get; set; }
    /// <summary>The last inclusive date in the same year. Neither date is a UTC instant.</summary>
    public DateOnly EndDate { get; set; }
    /// <summary>The portion of each date requested, set by the server.</summary>
    public LeaveDayPart DayPart { get; set; }
    /// <summary>The original charge. Restore this value rather than recalculating it under later rules.</summary>
    public decimal DaysTaken { get; set; }
    /// <summary>The lifecycle state that determines queue visibility and consumption.</summary>
    public LeaveStatus Status { get; set; }
    /// <summary>The deciding manager, absent while Pending and after employee cancellation.</summary>
    public long? DecidedById { get; set; }
    /// <summary>The UTC decision instant, present only for approval or rejection.</summary>
    public DateTime? DecidedAt { get; set; }
    /// <summary>The explanation visible to the employee only for a rejection.</summary>
    public string? RejectionReason { get; set; }
    /// <summary>The UTC submission instant used to order history and the review queue.</summary>
    public DateTime CreatedAt { get; set; }
    /// <summary>The UTC instant of the latest change, initially the submission time.</summary>
    public DateTime UpdatedAt { get; set; }
    /// <summary>
    /// The concurrency token checked on update. Each successful transition advances it from the reviewed value.
    /// </summary>
    public int Version { get; set; } = 1;
}
