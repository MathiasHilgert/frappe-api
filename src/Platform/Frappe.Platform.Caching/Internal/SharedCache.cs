using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Caching.Internal;

/// <summary>The platform's cache over HybridCache, which FusionCache implements.</summary>
internal sealed class SharedCache(HybridCache cache, IAfterCommit afterCommit, IOptions<CacheOptions> options) : ICache
{
    public ValueTask<T> GetOrCreateAsync<T>(
        CacheKey key,
        Func<CancellationToken, ValueTask<T>> create,
        TimeSpan lifetime,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(create);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        var memory = options.Value.MemoryLifetime;
        return cache.GetOrCreateAsync(
            key.Value,
            create,
            static (create, token) => create(token),
            new HybridCacheEntryOptions
            {
                Expiration = lifetime,
                LocalCacheExpiration = lifetime < memory ? lifetime : memory,
            },
            key.Family is { } family ? [family] : null,
            cancellationToken
        );
    }

    public ValueTask InvalidateAsync(CacheKey key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        return afterCommit.RunAsync(
            token =>
                key.Family is { } family ? cache.RemoveByTagAsync(family, token) : cache.RemoveAsync(key.Value, token),
            cancellationToken
        );
    }
}
