using Leave.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Tests;

// Only the test factory adds this application part.
[Route("api/test-only")]
public sealed class RoleProbeController : ControllerBase
{
    [Authorize(Policy = LeavePolicies.Employee)]
    [HttpGet("employee")]
    public IActionResult Employee() => NoContent();

    [Authorize(Policy = LeavePolicies.Manager)]
    [HttpGet("manager")]
    public IActionResult Manager() => NoContent();
}
