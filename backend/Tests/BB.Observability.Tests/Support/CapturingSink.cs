using System.Collections.Concurrent;
using System.Globalization;
using Serilog.Core;
using Serilog.Events;

namespace BB.Observability.Tests.Support;

/// <summary>Keeps every Serilog event the service writes, after enrichment, for assertions.</summary>
internal sealed class CapturingSink : ILogEventSink, IDisposable
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public bool Disposed { get; private set; }

    public IReadOnlyList<LogEvent> Events => [.. _events];

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    public void Dispose() => Disposed = true;

    public IReadOnlyList<LogEvent> RequestLines =>
        Events.Where(e => Scalar(e, "SourceContext") == "BB.Observability.RequestLogging.RequestLoggingMiddleware").ToList();

    public static string? Scalar(LogEvent logEvent, string property) =>
        logEvent.Properties.TryGetValue(property, out var value) && value is ScalarValue scalar
            ? Convert.ToString(scalar.Value, CultureInfo.InvariantCulture)
            : null;

    /// <summary>Everything an event would put in a log document: message, template and every property value.</summary>
    public static string Everything(LogEvent logEvent) =>
        logEvent.RenderMessage(CultureInfo.InvariantCulture) + " " + logEvent.MessageTemplate.Text + " "
        + string.Join(" ", logEvent.Properties.Select(p => p.Key + "=" + p.Value.ToString()));
}
