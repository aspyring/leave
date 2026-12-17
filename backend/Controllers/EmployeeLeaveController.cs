using Leave.Api.Auth;
using Leave.Api.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

[ApiController]
[Authorize(Policy = LeavePolicies.Employee)]
[Route("api/employee/requests")]
public sealed class EmployeeLeaveController(LeaveRequestService requests) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaveRequestResponse>>> ListOwnRequests(CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId))
        {
            return Challenge();
        }

        return Ok(await requests.ListOwnAsync(employeeId, cancellationToken));
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<LeaveRequestResponse>> GetOwnRequest(long id, CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId))
        {
            return Challenge();
        }

        var request = await requests.GetOwnAsync(employeeId, id, cancellationToken);
        return request is null ? Problem(statusCode: StatusCodes.Status404NotFound) : Ok(request);
    }
}
