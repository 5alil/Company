using System.Text.Json.Serialization;
using Elastic.CommonSchema.Serialization;
using Elastic.CommonSchema.Serilog;

namespace BB.Observability.Logging;

/// <summary>
/// The ECS document we write: ECS plus <c>http.route</c> (the endpoint's route template), which ECS itself does not
/// define. Without this subclass the formatter would put it under <c>labels</c>.
/// The converter attribute is not inherited from <see cref="Elastic.CommonSchema.EcsDocument"/>: without it the
/// Elasticsearch sink would serialize the subclass with plain property names (no <c>log.level</c>, <c>HttpRoute</c>).
/// </summary>
[JsonConverter(typeof(EcsDocumentJsonConverterFactory))]
public sealed class PlatformLogDocument : LogEventEcsDocument
{
    public string? HttpRoute { get; set; }

    protected override bool TryRead(string propertyName, out Type? type)
    {
        if (propertyName == LogFields.HttpRoute)
        {
            type = typeof(string);
            return true;
        }

        return base.TryRead(propertyName, out type);
    }

    protected override bool ReceiveProperty(string propertyName, object value)
    {
        if (propertyName != LogFields.HttpRoute)
        {
            return base.ReceiveProperty(propertyName, value);
        }

        HttpRoute = value as string;
        return true;
    }

    protected override void WriteAdditionalProperties(Action<string, object> write)
    {
        if (HttpRoute is not null)
        {
            write(LogFields.HttpRoute, HttpRoute);
        }

        base.WriteAdditionalProperties(write);
    }
}
