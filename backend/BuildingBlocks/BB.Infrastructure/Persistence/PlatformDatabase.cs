using System.Data.Common;
using System.Globalization;
using BB.Infrastructure.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;

namespace BB.Infrastructure.Persistence;

/// <summary>The connection string, pool, command timeout and readiness of a service's database (round-2 assessment A-05, A-06).</summary>
public static class PlatformDatabase
{
    internal const string MaxPoolSizeKey = "Max Pool Size";
    internal const string ConnectionTimeoutKey = "Connection Timeout";

    /// <summary>
    /// The named connection string with the pool limits of the "Database" section added, unless the connection string
    /// sets them itself. Throws when the connection string is missing or the section is invalid.
    /// </summary>
    public static string GetPlatformConnectionString(this IConfiguration configuration, string name)
    {
        var connectionString = configuration.GetConnectionString(name);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Connection string '{name}' is not configured.");
        }

        var withLimits = WithPoolLimits(connectionString, configuration.GetDatabaseOptions());
        // The pool's size as the connection string finally sets it, next to ODP.NET's odp.* gauges (round-3 A-08).
        var builder = new DbConnectionStringBuilder { ConnectionString = withLimits };
        if (int.TryParse(Convert.ToString(builder[MaxPoolSizeKey], CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxPoolSize))
        {
            DatabaseMetrics.MaxPoolSize = maxPoolSize;
        }

        return withLimits;
    }

    /// <summary>The validated "Database" section (defaults when it is missing).</summary>
    public static DatabaseOptions GetDatabaseOptions(this IConfiguration configuration)
    {
        var options = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        Validate(options);
        return options;
    }

    /// <summary>Command timeout in whole seconds, for <c>UseOracle(..., o => o.CommandTimeout(...))</c>.</summary>
    public static int CommandTimeoutSeconds(this DatabaseOptions options) => (int)Math.Ceiling(options.CommandTimeout.TotalSeconds);

    /// <summary>
    /// Adds the <c>database</c> readiness check: a pod that cannot get a connection to its database within
    /// <see cref="DatabaseOptions.ReadinessTimeout"/> leaves the load balancer instead of answering 500.
    /// </summary>
    public static IServiceCollection AddPlatformDatabaseReadiness<TDbContext>(this IServiceCollection services, IConfiguration configuration)
        where TDbContext : DbContext
    {
        EnableConnectionPoolMetrics();
        services.TryAddSingleton(Options.Create(configuration.GetDatabaseOptions()));
        services.AddHealthChecks().AddCheck<DatabaseReadinessCheck<TDbContext>>("database", tags: [PlatformHealth.ReadinessTag]);
        return services;
    }

    /// <summary>
    /// Makes ODP.NET publish its connection pool on the <c>Oracle.ManagedDataAccess.Core</c> meter (<c>odp.*</c>: active,
    /// free and pooled connections), which BB.Observability exports (round-3 A-08). Process-wide, so called once from
    /// every service's database registration.
    /// </summary>
    public static void EnableConnectionPoolMetrics() => OracleConfiguration.MetricsLevel = OracleMetricsLevel.ConnectionPool;

    internal static string WithPoolLimits(string connectionString, DatabaseOptions options)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        if (!builder.ContainsKey(MaxPoolSizeKey))
        {
            builder[MaxPoolSizeKey] = options.MaxPoolSize.ToString(CultureInfo.InvariantCulture);
        }

        if (!builder.ContainsKey(ConnectionTimeoutKey))
        {
            builder[ConnectionTimeoutKey] = ((int)Math.Ceiling(options.ConnectionTimeout.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        return builder.ConnectionString;
    }

    internal static void Validate(DatabaseOptions options)
    {
        var errors = new List<string>();
        if (options.MaxPoolSize is < 1 or > 500)
        {
            errors.Add($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.MaxPoolSize)} must be between 1 and 500.");
        }

        if (options.ConnectionTimeout < TimeSpan.FromSeconds(1))
        {
            errors.Add($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.ConnectionTimeout)} must be at least 1 second.");
        }

        if (options.CommandTimeout < TimeSpan.FromSeconds(1))
        {
            errors.Add($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.CommandTimeout)} must be at least 1 second (there is no 'no limit').");
        }

        if (options.ReadinessTimeout <= TimeSpan.Zero)
        {
            errors.Add($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.ReadinessTimeout)} must be positive.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", errors));
        }
    }
}
