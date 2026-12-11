using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BB.Grpc.Client;

/// <summary>
/// Settings of one gRPC target, section <c>Grpc:Clients:&lt;target&gt;</c> (docs/INTEGRATION-PLAN.md §5.2), e.g.
/// <c>Grpc:Clients:sales:Address = dns:///sales-api-grpc.company.svc.cluster.local:8081</c>.
/// </summary>
public sealed class GrpcClientOptions
{
    public const string SectionName = "Grpc:Clients";

    /// <summary>
    /// <c>dns:///&lt;release&gt;-grpc.&lt;namespace&gt;.svc.cluster.local:8081</c>: the <b>headless</b> Service name, which
    /// resolves to every ready pod (compose: <c>dns:///sales-api:8081</c>). <c>http://localhost:&lt;port&gt;</c> only in
    /// Development, with one local instance (D23).
    /// </summary>
    public string Address { get; set; } = string.Empty;

    /// <summary>Deadline of a call that sets none (D8). Every call has one.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Attempts of an idempotent method that failed with <c>UNAVAILABLE</c> (the first included; 1 = no retry).</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>How often the DNS name is resolved again (new pods after a scale-out get calls within this time).</summary>
    public TimeSpan DnsRefreshInterval { get; set; } = TimeSpan.FromSeconds(15);

    public CircuitBreakerSettings CircuitBreaker { get; set; } = new();

    public sealed class CircuitBreakerSettings
    {
        public bool Enabled { get; set; } = true;

        /// <summary>Opens when this share of the calls in <see cref="SamplingDuration"/> failed…</summary>
        public double FailureRatio { get; set; } = 0.5;

        /// <summary>…and at least this many calls were made in it.</summary>
        public int MinimumThroughput { get; set; } = 20;

        public TimeSpan SamplingDuration { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>How long an open circuit refuses calls (<c>UNAVAILABLE</c> at once) before it lets one through.</summary>
        public TimeSpan BreakDuration { get; set; } = TimeSpan.FromSeconds(15);
    }
}

/// <summary>Start-up checks of every gRPC target: refuses a non-<c>dns:///</c> address outside Development (D23).</summary>
internal sealed class GrpcClientOptionsValidator(IHostEnvironment environment) : IValidateOptions<GrpcClientOptions>
{
    public ValidateOptionsResult Validate(string? name, GrpcClientOptions options)
    {
        var section = $"{GrpcClientOptions.SectionName}:{name}";
        var failures = new List<string>();
        if (!Uri.TryCreate(options.Address, UriKind.Absolute, out var address))
        {
            failures.Add($"{section}:Address must be set, e.g. dns:///{name}-api-grpc.<namespace>.svc.cluster.local:8081.");
        }
        else if (!string.Equals(address.Scheme, "dns", StringComparison.OrdinalIgnoreCase) && !environment.IsDevelopment())
        {
            failures.Add(
                $"{section}:Address must start with dns:/// (the headless Service of every pod, so calls are balanced per call). "
                + $"'{options.Address}' is only allowed in Development.");
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            failures.Add($"{section}:Timeout must be positive: every call needs a deadline.");
        }

        if (options.MaxAttempts is < 1 or > 5)
        {
            failures.Add($"{section}:MaxAttempts must be between 1 and 5.");
        }

        if (options.DnsRefreshInterval <= TimeSpan.Zero)
        {
            failures.Add($"{section}:DnsRefreshInterval must be positive.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
