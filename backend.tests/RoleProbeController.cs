using Leave.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Tests;

// Only the test factory adds this application part.
/// <summary>
/// Isolates policy and exception handling from business logic using actions registered only in tests.
/// </summary>
/// <param name="state">The fixture-local mutation counter.</param>
[ApiController]
[Route("api/test-only")]
public sealed class RoleProbeController(ProbeState state) : ControllerBase
{
    /// <summary>Exercises the fallback policy without an explicit role.</summary>
    /// <returns>An empty success response if reached.</returns>
    [HttpGet("fallback")]
    public IActionResult Fallback() => NoContent();

    /// <summary>Exercises employee access independently of request ownership.</summary>
    /// <returns>An empty success response if authorised.</returns>
    [Authorize(Policy = LeavePolicies.Employee)]
    [HttpGet("employee")]
    public IActionResult Employee() => NoContent();

    /// <summary>Exercises manager access without reading employee data.</summary>
    /// <returns>An empty success response if authorised.</returns>
    [Authorize(Policy = LeavePolicies.Manager)]
    [HttpGet("manager")]
    public IActionResult Manager() => NoContent();

    /// <summary>Records whether an unsafe request reached the action past the browser guard.</summary>
    /// <returns>An empty success response after incrementing the counter.</returns>
    [Authorize(Policy = LeavePolicies.Manager)]
    [HttpPost("manager")]
    public IActionResult Mutate()
    {
        state.MutationCount++;
        return NoContent();
    }

    /// <summary>Raises a marked failure to test sanitisation.</summary>
    /// <exception cref="InvalidOperationException">Always thrown for the disclosure check.</exception>
    [AllowAnonymous]
    [HttpGet("error")]
    public IActionResult Error() => throw new InvalidOperationException(ProbeState.ExceptionMarker);
}

/// <summary>Provides observable test effects without changing leave records.</summary>
public sealed class ProbeState
{
    /// <summary>The synthetic exception text that must not reach clients or logs.</summary>
    public const string ExceptionMarker = "Private unexpected exception marker";
    /// <summary>The number of times the protected write probe was actually invoked.</summary>
    public int MutationCount { get; set; }
}
