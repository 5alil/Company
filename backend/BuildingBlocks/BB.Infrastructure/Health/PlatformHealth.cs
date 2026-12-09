namespace BB.Infrastructure.Health;

/// <summary>Health-check tags shared by every host.</summary>
public static class PlatformHealth
{
    /// <summary>
    /// Checks with this tag decide <c>GET /health/ready</c> (<c>MapPlatformReadiness</c>): a pod that fails one is taken
    /// out of the load balancer. Same value as <c>Platform.Authorization.Client.DependencyInjection.ReadinessTag</c>.
    /// </summary>
    public const string ReadinessTag = "ready";
}
