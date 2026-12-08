using Microsoft.AspNetCore.Http;

namespace BB.Observability.Errors;

/// <summary>
/// The error id of the current request, kept in <see cref="HttpContext.Items"/> by whoever created it (the exception
/// handler, Web.Bff's proxy error handler) so the problem details (<c>errorId</c>) and the request line
/// (<c>error.id</c>) carry the same value.
/// </summary>
public static class ErrorIdHttpContextExtensions
{
    private static readonly object Key = new();

    public static void SetErrorId(this HttpContext httpContext, ErrorId errorId) => httpContext.Items[Key] = errorId;

    public static ErrorId? GetErrorId(this HttpContext httpContext) =>
        httpContext.Items.TryGetValue(Key, out var value) && value is ErrorId errorId ? errorId : null;
}
