using Leave.Api.Auth;
using Leave.Api.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

[ApiController]
[Authorize(Policy = LeavePolicies.Employee)]
[Route("api/employee/requests")]
public sealed class EmployeeLeaveController(LeaveRequestService requests, LeaveBalanceService balances,
    ILogger<EmployeeLeaveController> logger) : ControllerBase
{
    [HttpGet("/api/employee/balances")]
    public async Task<ActionResult<LeaveBalanceResponse[]>> GetOwnBalances([FromQuery] int year,
        CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId)) return Challenge();
        if (!balances.Supports(year))
        {
            ModelState.AddModelError("year", LeaveBalanceService.UnsupportedYear);
            return ValidationProblem(ModelState);
        }
        var result = await balances.GetOwnBalancesAsync(employeeId, year, cancellationToken);
        return result is null ? Challenge() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<LeaveRequestResponse>> CreateRequest(CreateLeaveRequest request,
        CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId))
        {
            return Challenge();
        }
        var result = await requests.CreateAsync(employeeId, request.LeaveTypeCode!, request.StartDate!.Value,
            request.EndDate!.Value, cancellationToken);
        switch (result)
        {
            case LeaveRequestService.CreationResult.Created created:
                logger.LogInformation("Leave request {RequestId} submitted ({TraceId})", created.Request.Id,
                    HttpContext.TraceIdentifier);
                return CreatedAtAction(nameof(GetOwnRequest), new { id = created.Request.Id }, created.Request);
            case LeaveRequestService.CreationResult.Invalid invalid:
                logger.LogInformation("Leave submission validation rejected ({TraceId})", HttpContext.TraceIdentifier);
                ModelState.AddModelError(invalid.Field, invalid.Message);
                return ValidationProblem(ModelState);
            case LeaveRequestService.CreationResult.Overlap:
                logger.LogInformation("Leave submission overlap rejected ({TraceId})", HttpContext.TraceIdentifier);
                return Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "The dates overlap an active leave request.");
            case LeaveRequestService.CreationResult.MissingEmployee:
                return Challenge();
            default:
                throw new InvalidOperationException("Unknown leave submission result.");
        }
    }

    [HttpPost("{id:long}/cancel")]
    public async Task<ActionResult<LeaveRequestResponse>> CancelRequest(long id, CancelLeaveRequest input,
        CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId))
        {
            return Challenge();
        }

        var result = await requests.CancelAsync(employeeId, id, input.ReviewedVersion!.Value, cancellationToken);
        switch (result)
        {
            case LeaveRequestService.CancellationResult.Cancelled cancelled:
                logger.LogInformation("Leave request {RequestId} cancelled ({TraceId})", id, HttpContext.TraceIdentifier);
                return Ok(cancelled.Request);
            case LeaveRequestService.CancellationResult.MissingEmployee:
                return Challenge();
            case LeaveRequestService.CancellationResult.NotFound:
                return Problem(statusCode: StatusCodes.Status404NotFound);
            case LeaveRequestService.CancellationResult.Conflict:
                logger.LogInformation("Leave cancellation conflict for {RequestId} ({TraceId})", id, HttpContext.TraceIdentifier);
                return Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "This request has changed or is no longer pending.");
            default:
                throw new InvalidOperationException("Unknown leave cancellation result.");
        }
    }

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
