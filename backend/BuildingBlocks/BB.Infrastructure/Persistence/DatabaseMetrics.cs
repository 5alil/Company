using System.Diagnostics.Metrics;

namespace BB.Infrastructure.Persistence;

/// <summary>
/// <c>company.db.pool.max_size</c> on the <c>Company.Database</c> meter (round-3 A-08): the Oracle pool's limit, so a
/// dashboard can show <c>odp.number_of_active_connections</c> against it. Set from the final connection string.
/// </summary>
internal static class DatabaseMetrics
{
    public const string MeterName = "Company.Database";

    private static readonly Meter Meter = new(MeterName);

    static DatabaseMetrics() =>
        Meter.CreateObservableGauge(
            "company.db.pool.max_size",
            () => MaxPoolSize is { } size ? [new Measurement<int>(size)] : Array.Empty<Measurement<int>>(),
            unit: "{connection}",
            description: "Max Pool Size of the service's Oracle connection string.");

    public static int? MaxPoolSize { get; set; }
}
