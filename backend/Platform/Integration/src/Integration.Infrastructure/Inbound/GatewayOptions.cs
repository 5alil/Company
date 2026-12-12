namespace Integration.Infrastructure.Inbound;

/// <summary><c>Integration:Gateway</c>: limits of the partner endpoints (docs/INTEGRATION-PLAN.md §9, §14).</summary>
public sealed class GatewayOptions
{
    public const string SectionName = "Integration:Gateway";

    /// <summary>Largest webhook body (413 above it). Default 256 KB, as INT_INBOUND_MESSAGES keeps.</summary>
    public int MaxBodyBytes { get; set; } = Domain.InboundMessages.InboundMessage.MaxBodyBytes;

    /// <summary>How far <c>X-Partner-Timestamp</c> may be from this pod's clock, either way. Default 5 minutes.</summary>
    public TimeSpan TimestampTolerance { get; set; } = TimeSpan.FromMinutes(5);
}
