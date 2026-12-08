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

    // Not ECS fields: string values with these names go to labels.* (labels.kafka_topic, labels.job, ...). Logged as
    // strings, also the numbers: a non-string value would go to metadata.* instead.

    /// <summary><c>labels.job</c>: the background job of a run (<see cref="BackgroundRun"/>), e.g. <c>audit-retention</c>.</summary>
    public const string Job = "job";

    public const string KafkaTopic = "kafka_topic";
    public const string KafkaPartition = "kafka_partition";
    public const string KafkaOffset = "kafka_offset";
    public const string MessageId = "message_id";
    public const string EventType = "event_type";
}
