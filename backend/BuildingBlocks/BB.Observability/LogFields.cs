namespace BB.Observability;

/// <summary>
/// ECS field names (docs/LOGGING-PLAN.md §4). Used as log property / scope keys: the ECS formatter puts each value in
/// its ECS field instead of under <c>labels</c>.
/// </summary>
public static class LogFields
{
    public const string ServiceName = "service.name";
    public const string ServiceVersion = "service.version";
    public const string ServiceEnvironment = "service.environment";
    public const string HostName = "host.name";
    public const string TraceId = "trace.id";
    public const string SpanId = "span.id";
    public const string UserId = "user.id";
    public const string HttpRequestMethod = "http.request.method";
    public const string HttpResponseStatusCode = "http.response.status_code";
    public const string HttpRoute = "http.route";
    public const string UrlPath = "url.path";
    public const string EventDuration = "event.duration";
    public const string ErrorId = "error.id";
}
