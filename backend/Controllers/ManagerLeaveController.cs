using Leave.Api.Auth;
using Leave.Api.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

[ApiController]
[Authorize(Policy = LeavePolicies.Manager)]
[Route("api/manager/requests")]
public sealed class ManagerLeaveController(LeaveRequestService requests, ILogger<ManagerLeaveController> logger) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<IReadOnlyList<ManagerLeaveRequestResponse>>> ListPending(CancellationToken cancellationToken)
    {
        if (!await CanReviewAsync(cancellationToken))
        {
            return Challenge();
        }

        return Ok(await requests.ListPendingAsync(cancellationToken));
    }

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

    private async Task<bool> CanReviewAsync(CancellationToken cancellationToken) =>
        JwtAuthentication.TryGetUserId(User, out var managerId)
        && await requests.IsCurrentManagerAsync(managerId, cancellationToken);

    [HttpPost("{id:long}/approve")]
    public Task<ActionResult<LeaveRequestResponse>> Approve(long id, ApproveLeaveRequest input,
        CancellationToken cancellationToken) =>
        DecideAsync(id, input.ReviewedVersion!.Value, LeaveRequestService.Decision.Approve, null, cancellationToken);

    [HttpPost("{id:long}/reject")]
    public Task<ActionResult<LeaveRequestResponse>> Reject(long id, RejectLeaveRequest input,
        CancellationToken cancellationToken) =>
        DecideAsync(id, input.ReviewedVersion!.Value, LeaveRequestService.Decision.Reject, input.Reason, cancellationToken);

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
