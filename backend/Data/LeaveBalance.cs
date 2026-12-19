namespace Leave.Api.Data;

public sealed class LeaveBalance
{
    public long EmployeeId { get; init; }
    public required string LeaveTypeCode { get; init; }
    public int CalendarYear { get; init; }
    public decimal AllocatedDays { get; init; }
    public decimal RemainingDays { get; set; }
}
