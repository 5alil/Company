using AuthZ.Application.Abstractions;
using Platform.Authorization.Client.Cache;

namespace AuthZ.Api.Snapshots;

/// <summary>
/// <see cref="IPublishedSnapshots"/> over this service's own permission cache: Authorization reads its snapshot topic like
/// every other service (for its own enforcement), so it also knows what the topic holds.
/// </summary>
internal sealed class PublishedSnapshots(PermissionCache cache) : IPublishedSnapshots
{
    public bool IsReady => cache.IsReady;

    public IReadOnlySet<string>? Get(Guid userId) => cache.Get(userId);
}
