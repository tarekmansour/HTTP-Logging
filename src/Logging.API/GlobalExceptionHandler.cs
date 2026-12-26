using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;

namespace Logging.API;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        logger.LogError(
            exception,
            "Exception occurred: {Message} (TraceId: {TraceId})",
            exception.Message,
            traceId
        );

        var (statusCode, title, detail) = MapException(exception);

        await Results.Problem(
            title: title,
            statusCode: statusCode,
            detail: detail,
            extensions: new Dictionary<string, object?> { ["traceId"] = traceId }
        ).ExecuteAsync(httpContext);

        return true;
    }

    private static (int StatusCode, string Title, string Detail) MapException(Exception exception)
    {
        return exception switch
        {
            ArgumentNullException => (StatusCodes.Status400BadRequest, "Bad request", exception.Message),
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad request", exception.Message),
            // Never send the message of an unexpected exception: it can reveal internal details.
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred. Use the traceId to report it.")
        };
    }
}
