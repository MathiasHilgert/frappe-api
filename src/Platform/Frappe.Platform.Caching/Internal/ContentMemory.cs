using Frappe.Platform.Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Caching.Internal;

/// <summary>Remembers over the same cache as <see cref="SharedCache"/>, under keys no tenant can choose.</summary>
internal sealed class ContentMemory(HybridCache cache, IOptions<CacheOptions> options) : IContentMemory
{
    private static readonly HybridCacheEntryOptions ReadOnly = new()
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData,
    };

    public ValueTask<T?> RecallAsync<T>(ContentKey key, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(key);
        return cache.GetOrCreateAsync(
            key.Value,
            static _ => ValueTask.FromResult<T?>(null),
            ReadOnly,
            cancellationToken: cancellationToken
        );
    }

    public ValueTask RememberAsync<T>(ContentKey key, T value, TimeSpan lifetime, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        var memory = options.Value.MemoryLifetime;
        return cache.SetAsync(
            key.Value,
            value,
            new HybridCacheEntryOptions
            {
                Expiration = lifetime,
                LocalCacheExpiration = lifetime < memory ? lifetime : memory,
            },
            cancellationToken: cancellationToken
        );
    }
}
