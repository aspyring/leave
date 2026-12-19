using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Leave.Api.Data;

namespace Leave.Api.Leave;

public sealed record LeaveBalanceResponse(string LeaveTypeCode, int CalendarYear, decimal AllocatedDays, decimal RemainingDays);

public sealed record ManagerLeaveRequestResponse(long Id, long EmployeeId, string EmployeeDisplayName,
    string LeaveTypeCode, DateOnly StartDate, DateOnly EndDate, string DayPart, decimal DaysTaken,
    string Status, DateTime CreatedAt, DateTime UpdatedAt, int Version);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CancelLeaveRequest(
    [Required, Range(1, int.MaxValue)] [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? ReviewedVersion);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ApproveLeaveRequest(
    [Required, Range(1, int.MaxValue)] [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? ReviewedVersion);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RejectLeaveRequest(
    [Required, Range(1, int.MaxValue)] [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? ReviewedVersion,
    [Required] string? Reason);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateLeaveRequest(
    [Required, StringLength(16)] string? LeaveTypeCode,
    [Required] DateOnly? StartDate,
    [Required] DateOnly? EndDate);

public sealed record LeaveRequestResponse(long Id, string LeaveTypeCode, DateOnly StartDate, DateOnly EndDate,
    string DayPart, decimal DaysTaken, string Status, DateTime CreatedAt, DateTime UpdatedAt,
    long? DecidedById, DateTime? DecidedAt, string? RejectionReason, int Version)
{
    internal static LeaveRequestResponse From(LeaveRequest request) =>
        new(request.Id, request.LeaveTypeCode, request.StartDate, request.EndDate, request.DayPart.ToString(),
            request.DaysTaken, request.Status.ToString(), request.CreatedAt, request.UpdatedAt, request.DecidedById,
            request.DecidedAt, request.RejectionReason, request.Version);
}
