using Leave.Api.Auth;
using Leave.Api.Leave;
using Leave.Api.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

/// <summary>
/// Provides shared review, versioned decisions and read-only decision history to managers.
/// </summary>
/// <param name="requests">The shared service that enforces request rules.</param>
/// <param name="notifications">Attempts a local email only for a confirmed manager decision.</param>
/// <param name="logger">The logger for correlated events without private request content.</param>
[ApiController]
[Authorize(Policy = LeavePolicies.Manager)]
[Route("api/manager/requests")]
public sealed class ManagerLeaveController(LeaveRequestService requests, LeaveDecisionNotificationService notifications,
    ILogger<ManagerLeaveController> logger) : ControllerBase
{
    /// <summary>Checks the current role before reading across employee boundaries.</summary>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The Pending queue or an authentication challenge.</returns>
    [HttpGet("pending")]
    public async Task<ActionResult<IReadOnlyList<ManagerLeaveRequestResponse>>> ListPending(CancellationToken cancellationToken)
    {
        if (!await CanReviewAsync(cancellationToken))
        {
            return Challenge();
        }

        return Ok(await requests.ListPendingAsync(cancellationToken));
    }

    /// <summary>Checks the current manager role before disclosing decisions across employees.</summary>
    /// <param name="cancellationToken">Signals cancellation of the read.</param>
    /// <returns>Shared decisions, newest first, or an authentication challenge.</returns>
    [HttpGet("history")]
    public async Task<ActionResult<IReadOnlyList<ManagerDecisionResponse>>> ListHistory(CancellationToken cancellationToken)
    {
        if (!await CanReviewAsync(cancellationToken))
        {
            return Challenge();
        }

        return Ok(await requests.ListHistoryAsync(cancellationToken));
    }

    /// <summary>Loads a single actionable request for review.</summary>
    /// <param name="id">The request identifier.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>A Pending snapshot, 404 if unavailable or an authentication challenge.</returns>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<ManagerLeaveRequestResponse>> GetRequest(long id, CancellationToken cancellationToken)
    {
        if (!await CanReviewAsync(cancellationToken))
        {
            return Challenge();
        }

        var request = await requests.GetForManagerAsync(id, cancellationToken);
        return request is null ? Problem(statusCode: StatusCodes.Status404NotFound) : Ok(request);
    }

    /// <summary>Rechecks the account behind the role claim before exposing queue data.</summary>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>True when the subject is still a manager.</returns>
    private async Task<bool> CanReviewAsync(CancellationToken cancellationToken) =>
        JwtAuthentication.TryGetUserId(User, out var managerId)
        && await requests.IsCurrentManagerAsync(managerId, cancellationToken);

    /// <summary>Confirms approval without accepting a reason or manager identifier.</summary>
    /// <param name="id">The request identifier.</param>
    /// <param name="input">The reviewed revision and, for rejection, the explanation.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The saved approval or a decision error.</returns>
    [HttpPost("{id:long}/approve")]
    public Task<ActionResult<LeaveRequestResponse>> Approve(long id, ApproveLeaveRequest input,
        CancellationToken cancellationToken) =>
        DecideAsync(id, input.ReviewedVersion!.Value, LeaveRequestService.Decision.Approve, null, cancellationToken);

    /// <summary>Requests rejection with a mandatory employee-facing explanation.</summary>
    /// <param name="id">The request identifier.</param>
    /// <param name="input">The reviewed revision and, for rejection, the explanation.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The saved rejection or a decision error.</returns>
    [HttpPost("{id:long}/reject")]
    public Task<ActionResult<LeaveRequestResponse>> Reject(long id, RejectLeaveRequest input,
        CancellationToken cancellationToken) =>
        DecideAsync(id, input.ReviewedVersion!.Value, LeaveRequestService.Decision.Reject, input.Reason, cancellationToken);

    /// <summary>Maps both actions consistently and logs the outcome without the rejection text.</summary>
    /// <param name="id">The request identifier.</param>
    /// <param name="reviewedVersion">The version seen when the caller reviewed the request.</param>
    /// <param name="decision">The action selected by the manager endpoint.</param>
    /// <param name="reason">The employee-facing explanation required for rejection.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The committed snapshot, 400 for invalid text, 401 for invalid identity, 404 for absence or 409 for stale review.</returns>
    private async Task<ActionResult<LeaveRequestResponse>> DecideAsync(long id, int reviewedVersion,
        LeaveRequestService.Decision decision, string? reason, CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var managerId))
        {
            return Challenge();
        }

        var result = await requests.DecideAsync(managerId, id, reviewedVersion, decision, reason, cancellationToken);
        switch (result)
        {
            case LeaveRequestService.DecisionResult.Decided decided:
                logger.LogInformation("Leave request {RequestId} {Status} ({TraceId})",
                    id, decided.Request.Status, HttpContext.TraceIdentifier);
                // DecideAsync has disposed the committed transaction and released the employee lock.
                await notifications.NotifyAsync(decided.Request, managerId, HttpContext.TraceIdentifier);
                return Ok(decided.Request);
            case LeaveRequestService.DecisionResult.InvalidReason:
                ModelState.AddModelError("reason", "Enter a non-blank reason without null characters.");
                return ValidationProblem(ModelState);
            case LeaveRequestService.DecisionResult.InvalidManager:
                return Challenge();
            case LeaveRequestService.DecisionResult.NotFound:
                return Problem(statusCode: StatusCodes.Status404NotFound);
            case LeaveRequestService.DecisionResult.Conflict:
                logger.LogInformation("Leave decision conflict for request {RequestId} ({TraceId})",
                    id, HttpContext.TraceIdentifier);
                return Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "This request has changed or is no longer pending. Reload and review before deciding.");
            default:
                throw new InvalidOperationException("Unknown leave decision result.");
        }
    }
}
