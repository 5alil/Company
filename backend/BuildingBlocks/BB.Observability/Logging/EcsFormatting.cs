using System.Globalization;
using System.Text;
using Elastic.CommonSchema.Serilog;
using Serilog.Events;
using Serilog.Parsing;

namespace BB.Observability.Logging;

/// <summary>How a Serilog event becomes an ECS document, the same for the Elasticsearch sink and the ECS console.</summary>
internal static class EcsFormatting
{
    /// <summary>
    /// Properties not copied to <c>labels</c>: the duplicates of <c>trace.id</c> / <c>span.id</c> that
    /// Microsoft.Extensions.Logging adds as scope values, and <c>http.route</c>, which has its own field.
    /// </summary>
    private static readonly HashSet<string> FilteredProperties = ["TraceId", "SpanId", "ParentId", LogFields.HttpRoute];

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

        return document;
    }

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
