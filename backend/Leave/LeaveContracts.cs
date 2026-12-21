using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Leave.Api.Data;

namespace Leave.Api.Leave;

/// <summary>Associates a saved outcome with the people shown in the shared manager history.</summary>
/// <param name="EmployeeId">The request owner's stable identifier.</param>
/// <param name="EmployeeDisplayName">The employee's current display name.</param>
/// <param name="ManagerDisplayName">The current display name for the saved deciding manager ID.</param>
/// <param name="Request">The original charge, period and decision metadata, not a new calculation.</param>
public sealed record ManagerDecisionResponse(long EmployeeId, string EmployeeDisplayName,
    string ManagerDisplayName, LeaveRequestResponse Request);

/// <summary>Describes one calendar date without mixing a provisional annotation into its name.</summary>
/// <param name="Date">The date in Mauritius, without a time or offset.</param>
/// <param name="Name">The stored names or explanatory label for an additional holiday.</param>
/// <param name="Provisional">Whether the official date still awaits confirmation.</param>
public sealed record PublicHolidayResponse(DateOnly Date, string Name, bool Provisional);

/// <summary>Reports a reconciled entitlement for one category in the requested year.</summary>
/// <param name="LeaveTypeCode">The category code that selects the yearly allowance.</param>
/// <param name="CalendarYear">The year of the leave dates.</param>
/// <param name="AllocatedDays">The allowance before consumption.</param>
/// <param name="RemainingDays">The allowance after Pending and Approved charges.</param>
public sealed record LeaveBalanceResponse(string LeaveTypeCode, int CalendarYear, decimal AllocatedDays, decimal RemainingDays);

/// <summary>
/// Provides the reviewer with employee identity and a Pending snapshot, without account credentials or
/// private decision history.
/// </summary>
/// <param name="Id">The request key used in API routes.</param>
/// <param name="EmployeeId">The owning employee account, not the reviewer.</param>
/// <param name="EmployeeDisplayName">The employee name shown in the shared queue.</param>
/// <param name="LeaveTypeCode">The category code that selects the yearly allowance.</param>
/// <param name="StartDate">The inclusive first date and source of the allocation year.</param>
/// <param name="EndDate">The inclusive last date in the same year.</param>
/// <param name="DayPart">The stored day portion, independent of later calendar corrections.</param>
/// <param name="DaysTaken">The duration charged at submission.</param>
/// <param name="Status">The state at the time of this snapshot.</param>
/// <param name="CreatedAt">The UTC submission time.</param>
/// <param name="UpdatedAt">The UTC time of the latest mutation.</param>
/// <param name="Version">The revision to send back unchanged when acting on this snapshot.</param>
public sealed record ManagerLeaveRequestResponse(long Id, long EmployeeId, string EmployeeDisplayName,
    string LeaveTypeCode, DateOnly StartDate, DateOnly EndDate, string DayPart, decimal DaysTaken,
    string Status, DateTime CreatedAt, DateTime UpdatedAt, int Version);

/// <summary>
/// Identifies the snapshot the owner intends to cancel. The route and claims supply the request and owner.
/// </summary>
/// <param name="ReviewedVersion">A required positive JSON integer. Stale revisions cannot authorise a transition.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CancelLeaveRequest(
    [Required, Range(1, int.MaxValue)] [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? ReviewedVersion);

/// <summary>Confirms approval of a specific revision, not whichever revision is current on arrival.</summary>
/// <param name="ReviewedVersion">A required positive JSON integer. Stale revisions cannot authorise a transition.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ApproveLeaveRequest(
    [Required, Range(1, int.MaxValue)] [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? ReviewedVersion);

/// <summary>Carries a versioned rejection and the explanation the employee will see.</summary>
/// <param name="ReviewedVersion">A required positive JSON integer. Stale revisions cannot authorise a transition.</param>
/// <param name="Reason">The required explanation, trimmed and checked for null characters by the service.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RejectLeaveRequest(
    [Required, Range(1, int.MaxValue)] [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? ReviewedVersion,
    [Required] string? Reason);

/// <summary>
/// Accepts only the category, dates and logical period. Unknown fields are rejected so callers cannot supply ownership,
/// duration, status or audit values.
/// </summary>
/// <param name="LeaveTypeCode">The category code that selects the yearly allowance.</param>
/// <param name="StartDate">The inclusive first date and source of the allocation year.</param>
/// <param name="EndDate">The inclusive last date in the same year.</param>
/// <param name="DayPart">Omission preserves full-day clients. An explicit null is not a period.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateLeaveRequest(
    [Required, StringLength(16)] string? LeaveTypeCode,
    [Required] DateOnly? StartDate,
    [Required] DateOnly? EndDate,
    string? DayPart = "FullDay");

/// <summary>Returns the saved request to its owner or as confirmation of a manager decision.</summary>
/// <param name="Id">The request key used in API routes.</param>
/// <param name="LeaveTypeCode">The category code that selects the yearly allowance.</param>
/// <param name="StartDate">The inclusive first date and source of the allocation year.</param>
/// <param name="EndDate">The inclusive last date in the same year.</param>
/// <param name="DayPart">The stored day portion, independent of later calendar corrections.</param>
/// <param name="DaysTaken">The duration charged at submission.</param>
/// <param name="Status">The state at the time of this snapshot.</param>
/// <param name="CreatedAt">The UTC submission time.</param>
/// <param name="UpdatedAt">The UTC time of the latest mutation.</param>
/// <param name="DecidedById">The manager key for approval or rejection, otherwise null.</param>
/// <param name="DecidedAt">The UTC manager decision time, otherwise null.</param>
/// <param name="RejectionReason">The saved explanation for a rejection, otherwise null.</param>
/// <param name="Version">The revision to send back unchanged when acting on this snapshot.</param>
public sealed record LeaveRequestResponse(long Id, string LeaveTypeCode, DateOnly StartDate, DateOnly EndDate,
    string DayPart, decimal DaysTaken, string Status, DateTime CreatedAt, DateTime UpdatedAt,
    long? DecidedById, DateTime? DecidedAt, string? RejectionReason, int Version)
{
    /// <summary>Copies persisted values without recalculating the historical charge.</summary>
    /// <param name="request">The request read from storage or saved by the transaction.</param>
    /// <returns>A detached response with textual status and day part.</returns>
    internal static LeaveRequestResponse From(LeaveRequest request) =>
        new(request.Id, request.LeaveTypeCode, request.StartDate, request.EndDate, request.DayPart.ToString(),
            request.DaysTaken, request.Status.ToString(), request.CreatedAt, request.UpdatedAt, request.DecidedById,
            request.DecidedAt, request.RejectionReason, request.Version);
}
