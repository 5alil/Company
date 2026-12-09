using BB.Application.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace BB.Caching;

/// <summary>
/// <see cref="ICacheInvalidator"/> over <see cref="HybridCache.RemoveByTagAsync(string, CancellationToken)"/>: expires the
/// tagged entries in this pod's memory and in Redis, and the FusionCache backplane tells the other pods of the service to
/// drop their memory copies. Never throws for cache errors (the change is committed already): they are logged, and the
/// cache durations bound the staleness.
/// </summary>
internal sealed partial class HybridCacheInvalidator(HybridCache cache, ILogger<HybridCacheInvalidator> logger) : ICacheInvalidator
{
    public async Task InvalidateAsync(params string[] tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        foreach (var tag in tags)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tag, nameof(tags));
        }

        foreach (var tag in tags.Distinct(StringComparer.Ordinal))
        {
            try
            {
                // Deliberately not cancellable: the caller's request may be gone, the commit is not.
                await cache.RemoveByTagAsync(tag, CancellationToken.None);
            }
            catch (Exception exception)
            {
                InvalidationFailed(logger, exception, tag);
            }
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Cache invalidation of tag {CacheTag} failed; cached copies expire on their own")]
    private static partial void InvalidationFailed(ILogger logger, Exception exception, string cacheTag);
}
