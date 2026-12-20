using Microsoft.AspNetCore.Diagnostics;

namespace Leave.Api;

/// <summary>
/// Converts unexpected failures to a generic 500. Log the type and trace identifier, not potentially
/// sensitive provider messages or request values.
/// </summary>
/// <param name="logger">The logger for correlated events without private request content.</param>
internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError("Unexpected API error ({ExceptionType}, {TraceId})",
            exception.GetType().Name, context.TraceIdentifier);
        await Results.Problem(statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context);
        return true;
    }
}
