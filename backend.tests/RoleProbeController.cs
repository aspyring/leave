using Leave.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Tests;

// Only the test factory adds this application part.
[ApiController]
[Route("api/test-only")]
public sealed class RoleProbeController(ProbeState state) : ControllerBase
{
    [HttpGet("fallback")]
    public IActionResult Fallback() => NoContent();

    [Authorize(Policy = LeavePolicies.Employee)]
    [HttpGet("employee")]
    public IActionResult Employee() => NoContent();

    [Authorize(Policy = LeavePolicies.Manager)]
    [HttpGet("manager")]
    public IActionResult Manager() => NoContent();

    [Authorize(Policy = LeavePolicies.Manager)]
    [HttpPost("manager")]
    public IActionResult Mutate()
    {
        state.MutationCount++;
        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("error")]
    public IActionResult Error() => throw new InvalidOperationException(ProbeState.ExceptionMarker);
}

public sealed class ProbeState
{
    public const string ExceptionMarker = "Private unexpected exception marker";
    public int MutationCount { get; set; }
}
