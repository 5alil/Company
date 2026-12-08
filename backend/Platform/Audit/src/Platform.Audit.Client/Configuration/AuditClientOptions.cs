namespace Platform.Audit.Client.Configuration;

/// <summary>Settings of <c>Platform.Audit.Client</c> in a service (section <c>Audit</c>).</summary>
public sealed class AuditClientOptions
{
    public const string SectionName = "Audit";

    /// <summary>
    /// The service recorded as <c>Service</c> of every entry (<c>Sales</c>), and as the system actor's name for changes made
    /// with no signed-in user (Kafka consumers, start-up seeding, background jobs). Set by <c>AddPlatformAudit</c>.
    /// </summary>
    public string ServiceName { get; set; } = string.Empty;
}
