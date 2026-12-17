using Microsoft.AspNetCore.Diagnostics;

namespace Leave.Api;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError("Unexpected API error ({ExceptionType}, {TraceId})",
            exception.GetType().Name, context.TraceIdentifier);
        await Results.Problem(statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context);
        return true;
    }
}
