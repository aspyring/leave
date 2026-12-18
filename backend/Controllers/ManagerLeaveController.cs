using Leave.Api.Auth;
using Leave.Api.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

[ApiController]
[Authorize(Policy = LeavePolicies.Manager)]
[Route("api/manager/requests")]
public sealed class ManagerLeaveController(LeaveRequestService requests) : ControllerBase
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
}
