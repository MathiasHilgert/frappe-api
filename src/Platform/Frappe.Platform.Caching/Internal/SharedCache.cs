using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Caching.Internal;

/// <summary>The platform's cache over HybridCache, which FusionCache implements.</summary>
internal sealed class SharedCache(
    HybridCache cache,
    IAfterCommit afterCommit,
    ICurrentPrincipal principal,
    IOptions<CacheOptions> options
) : ICache
{
    private static readonly HybridCacheEntryOptions ReadOnly = new()
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData,
    };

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

        if (key.IsGlobal && principal.TenantId is not null)
            return ReadOrCreateApartAsync(key, create, cancellationToken);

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

    /// <summary>
    /// A global value in the work of a tenant: served when it is there, and otherwise created for this caller alone.
    /// What that work creates may be the tenant's, so it is neither kept nor shared with a caller that waits for the
    /// same key.
    /// </summary>
    private async ValueTask<T> ReadOrCreateApartAsync<T>(
        CacheKey key,
        Func<CancellationToken, ValueTask<T>> create,
        CancellationToken cancellationToken
    )
    {
        var kept = await cache.GetOrCreateAsync(
            key.Value,
            static _ => ValueTask.FromResult(default(T)),
            ReadOnly,
            key.Family is { } family ? [family] : null,
            cancellationToken
        );

        // A value that is the default of its type reads as one that is not there, and is created again: never wrong.
        return kept is null || EqualityComparer<T>.Default.Equals(kept, default)
            ? await create(cancellationToken)
            : kept;
    }
}
