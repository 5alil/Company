namespace AuthZ.Application.Abstractions;

/// <summary>
/// What the effective-permissions topic holds now, as read back by this service's own snapshot consumer. Lets
/// Authorization find users whose latest snapshot is missing or out of date (for example after the topic was recreated).
/// </summary>
public interface IPublishedSnapshots
{
    /// <summary>True once the whole topic has been read.</summary>
    bool IsReady { get; }

    /// <summary>The permissions in the user's latest snapshot; null when the topic has none for the user.</summary>
    IReadOnlySet<string>? Get(Guid userId);
}
