namespace Leave.Api.Data;

public enum LeaveStatus { Pending, Approved, Rejected, Cancelled }

public enum LeaveDayPart { FullDay, Morning, Afternoon }

public sealed class LeaveRequest
{
    public long Id { get; set; }
    public long EmployeeId { get; set; }
    public required string LeaveTypeCode { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public LeaveDayPart DayPart { get; set; }
    public decimal DaysTaken { get; set; }
    public LeaveStatus Status { get; set; }
    public long? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int Version { get; set; } = 1;
}
