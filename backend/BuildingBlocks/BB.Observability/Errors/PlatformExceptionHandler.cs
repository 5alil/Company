using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace BB.Observability.Errors;

/// <summary>
/// An unhandled exception in an endpoint (docs/LOGGING-PLAN.md §6): a new <see cref="ErrorId"/>, logged once at
/// <c>Error</c> with the exception and <c>error.id</c>, kept in the request (so the request line carries it at
/// <c>Warning</c>), and a 500 problem with <c>errorId</c> and <c>traceId</c> only: never the exception's message,
/// type or stack trace, in any environment.
/// <para>
/// A request the client cancelled never reaches this handler: ASP.NET Core's exception handler middleware answers
/// it with 499 and logs it at <c>Debug</c>, so it is not an error.
/// </para>
/// </summary>
internal sealed partial class PlatformExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<PlatformExceptionHandler> logger) : IExceptionHandler
{
    internal const string Title = "An unexpected error occurred.";
    internal const string Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var errorId = ErrorId.New();
        httpContext.SetErrorId(errorId);

        // The middleware has cleared the endpoint by now; its feature keeps the one that failed.
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? httpContext.GetEndpoint();
        var route = (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? (httpContext.Request.PathBase + httpContext.Request.Path).Value;

        using (logger.BeginScope(new Dictionary<string, object> { [LogFields.ErrorId] = errorId.Value }))
        {
            UnhandledException(logger, exception, httpContext.Request.Method, route ?? "/");
        }

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        // The exception is not passed on: nothing about it goes into the answer. errorId and traceId are added by
        // the problem details customization (ObservabilityExtensions).
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = Title,
                Type = Type,
            },
        });
        return true;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Route}")]
    private static partial void UnhandledException(ILogger logger, Exception exception, string method, string route);
}
