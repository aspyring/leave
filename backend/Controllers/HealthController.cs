using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace Leave.Api.Controllers;

/// <summary>
/// Separates anonymous API liveness from database reachability without disclosing connection details.
/// </summary>
/// <param name="database">The application data source used to probe PostgreSQL.</param>
[ApiController]
[AllowAnonymous]
[Route("api/health")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HealthController(NpgsqlDataSource database) : ControllerBase
{
    /// <summary>Checks whether the API can respond without depending on storage.</summary>
    /// <returns>A successful liveness response.</returns>
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });

    /// <summary>Executes a minimal query, not a schema or seed integrity check.</summary>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>A success response or 503 on a provider failure.</returns>
    [HttpGet("database")]
    public async Task<IActionResult> GetDatabase(CancellationToken cancellationToken)
    {
        try
        {
            await using var command = database.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return Ok(new { status = "ok" });
        }
        catch (NpgsqlException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "unavailable" });
        }
    }
}
