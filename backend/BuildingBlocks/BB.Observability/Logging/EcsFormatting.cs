using System.Globalization;
using System.Text;
using Elastic.CommonSchema;
using Elastic.CommonSchema.Serilog;
using Serilog.Events;
using Serilog.Parsing;

namespace BB.Observability.Logging;

/// <summary>How a Serilog event becomes an ECS document, the same for the Elasticsearch sink and the ECS console.</summary>
internal static class EcsFormatting
{
    /// <summary>
    /// Properties not copied to <c>labels</c>: the duplicates of <c>trace.id</c> / <c>span.id</c> that
    /// Microsoft.Extensions.Logging adds as scope values, <c>http.route</c>, which has its own field, and a browser
    /// error's id and message as message template values (they are in <c>error.id</c> / <c>error.message</c>) and its
    /// browser time (in <c>event.created</c>).
    /// </summary>
    private static readonly HashSet<string> FilteredProperties =
    [
        "TraceId", "SpanId", "ParentId", LogFields.HttpRoute,
        LogFields.BrowserErrorId, LogFields.BrowserErrorMessage, LogFields.BrowserOccurredAt,
    ];

    public static EcsTextFormatterConfiguration<PlatformLogDocument> Configuration() => new()
    {
        // user.name / user.domain would be the operating system account; the user is user.id only (§11).
        IncludeUser = false,
        LogEventPropertiesToFilter = FilteredProperties,
        MapCustom = Map,
    };

    private static PlatformLogDocument Map(PlatformLogDocument document, LogEvent logEvent)
    {
        // Strings without quotes, like the console's {Message:lj}: "HTTP GET /customers answered 200", not "HTTP \"GET\" ...".
        document.Message = RenderLiteral(logEvent);

        if (logEvent.Properties.TryGetValue(LogFields.HttpRoute, out var route) && route is ScalarValue { Value: string template })
        {
            document.HttpRoute = template;
        }

        // Elastic.CommonSchema gives every document the same cached Service object and writes service.* values into it.
        // With one service per process that never showed, but Web.Bff also writes web-frontend documents (browser
        // errors): the Elasticsearch sink serializes later, in batches, and saw whichever name was written last. Each
        // document gets a Service of its own, from its own event.
        document.Service = OwnService(document.Service, logEvent);

        // A browser error: event.created is when it happened in the browser; @timestamp stays when it was received.
        if (logEvent.Properties.TryGetValue(LogFields.BrowserOccurredAt, out var occurred)
            && occurred is ScalarValue { Value: DateTimeOffset occurredAt })
        {
            document.Event ??= new Event();
            document.Event.Created = occurredAt;
        }

        return document;
    }

    private static Service? OwnService(Service? shared, LogEvent logEvent)
    {
        var name = StringProperty(logEvent, LogFields.ServiceName);
        if (name is null)
        {
            return shared;
        }

        return new Service
        {
            Name = name,
            Version = StringProperty(logEvent, LogFields.ServiceVersion),
            Environment = StringProperty(logEvent, LogFields.ServiceEnvironment),
            Type = shared?.Type,
        };
    }

    private static string? StringProperty(LogEvent logEvent, string name) =>
        logEvent.Properties.TryGetValue(name, out var value) && value is ScalarValue { Value: string text } ? text : null;

    internal static string RenderLiteral(LogEvent logEvent)
    {
        var builder = new StringBuilder();
        using var writer = new StringWriter(builder, CultureInfo.InvariantCulture);
        foreach (var token in logEvent.MessageTemplate.Tokens)
        {
            switch (token)
            {
                case TextToken text:
                    writer.Write(text.Text);
                    break;
                case PropertyToken property when logEvent.Properties.TryGetValue(property.PropertyName, out var value):
                    if (value is ScalarValue { Value: string s })
                    {
                        writer.Write(s);
                    }
                    else
                    {
                        value.Render(writer, property.Format, CultureInfo.InvariantCulture);
                    }

                    break;
                default:
                    writer.Write(token.ToString());
                    break;
            }
        }

        writer.Flush();
        return builder.ToString();
    }
}
