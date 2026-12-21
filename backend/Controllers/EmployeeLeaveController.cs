using Leave.Api.Auth;
using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

/// <summary>
/// Scopes employee operations to the authenticated subject. No route or body selects another employee.
/// </summary>
/// <param name="requests">The shared service that enforces request rules.</param>
/// <param name="balances">The balance service using the same database context.</param>
/// <param name="logger">The logger for correlated events without private request content.</param>
[ApiController]
[Authorize(Policy = LeavePolicies.Employee)]
[Route("api/employee/requests")]
public sealed class EmployeeLeaveController(LeaveRequestService requests, LeaveBalanceService balances,
    ILogger<EmployeeLeaveController> logger) : ControllerBase
{
    /// <summary>Returns the complete checked calendar used by the employee request preview.</summary>
    /// <param name="year">The supported allocation year requested by the employee.</param>
    /// <param name="cancellationToken">Cancels the reference data read.</param>
    /// <returns>Dates in ascending order, a year validation problem or an authentication challenge.</returns>
    [HttpGet("/api/employee/public-holidays")]
    public async Task<ActionResult<PublicHolidayResponse[]>> GetPublicHolidays([FromQuery] int year,
        CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out _)) return Challenge();
        if (!balances.Supports(year))
        {
            ModelState.AddModelError("year", LeaveBalanceService.UnsupportedYear);
            return ValidationProblem(ModelState);
        }

        var rows = await requests.ReadHolidaysAsync(year, cancellationToken);
        return Ok(rows.Select(h => new PublicHolidayResponse(h.HolidayDate, h.Name,
            h.HolidayDate == PublicHolidaySeed.ProvisionalEid)).ToArray());
    }

    /// <summary>Reads one supported year without creating or repairing balances.</summary>
    /// <param name="year">The calendar year in which the leave starts.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Both categories, a year validation problem or an authentication challenge.</returns>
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

    /// <summary>Submits the validated input without accepting server-controlled fields.</summary>
    /// <param name="request">The category and inclusive dates accepted by model validation.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>201 with a detail link after commit, 400 for field errors, 409 for overlap or 401 for an invalid employee.</returns>
    [HttpPost]
    public async Task<ActionResult<LeaveRequestResponse>> CreateRequest(CreateLeaveRequest request,
        CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId))
        {
            return Challenge();
        }
        var result = await requests.CreateAsync(employeeId, request.LeaveTypeCode!, request.StartDate!.Value,
            request.EndDate!.Value, request.DayPart, cancellationToken);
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

    /// <summary>Attempts cancellation on the reviewed version only.</summary>
    /// <param name="id">The request identifier.</param>
    /// <param name="input">The version confirmed by the owner.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The saved request, 404 for missing or foreign records, 409 for stale state or 401 for a lost identity.</returns>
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

    /// <summary>Lists only the signed-in employee's history.</summary>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>All owned snapshots or an authentication challenge.</returns>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaveRequestResponse>>> ListOwnRequests(CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var employeeId))
        {
            return Challenge();
        }

        // Personal history relies on the signed employee role until token expiry. Unlike writes, it does not
        // recheck the current account role, but still filters by the signed subject.
        return Ok(await requests.ListOwnAsync(employeeId, cancellationToken));
    }

    /// <summary>Retrieves one owned history entry, including any decision explanation.</summary>
    /// <param name="id">The request identifier.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>An owned snapshot, a non-disclosing 404 or an authentication challenge.</returns>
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
