namespace Notification.Api;

/// <summary>Settings of the Notification service (section <c>Notification</c>).</summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notification";

    /// <summary>
    /// The one consumer group of every Notification pod on <c>notification.realtime.v1</c>, so each message is forwarded
    /// once (the SignalR backplane then reaches every pod's connections).
    /// </summary>
    public string ConsumerGroupId { get; set; } = "notification-realtime";

    /// <summary>
    /// Older messages are skipped (debug log): a backlog after an outage must not flood the clients, and they get
    /// <c>resync</c> on reconnect anyway.
    /// </summary>
    public TimeSpan MaxMessageAge { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Wait after the backplane connection is restored before sending <c>resync</c>, so the SignalR channels are subscribed
    /// again before the clients refetch.
    /// </summary>
    public TimeSpan ResyncDelay { get; set; } = TimeSpan.FromSeconds(1);
}
