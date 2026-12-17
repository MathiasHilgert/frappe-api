using Microsoft.Extensions.Caching.Distributed;

namespace Frappe.Platform.Caching.Internal;

/// <summary>
/// The second level: one Valkey string per value, with the lifetime the first level decided. The first level only
/// ever awaits, so the blocking half of the contract is refused instead of hiding a thread that waits.
/// </summary>
internal sealed class ValkeyDistributedCache(ValkeyConnection valkey, TimeProvider time) : IDistributedCache
{
    private const string Prefix = "frappe:cache:";

    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var database = await valkey.DatabaseAsync();
        return await database.StringGetAsync(Prefix + key);
    }

    public async Task SetAsync(
        string key,
        byte[] value,
        DistributedCacheEntryOptions options,
        CancellationToken token = default
    )
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(options);
        var lifetime = options.AbsoluteExpirationRelativeToNow
            ?? options.AbsoluteExpiration - time.GetUtcNow()
            ?? throw new NotSupportedException("A cached value always has a lifetime.");
        if (lifetime <= TimeSpan.Zero)
            return;

        var database = await valkey.DatabaseAsync();
        await database.StringSetAsync(Prefix + key, value, lifetime);
    }

    public async Task RemoveAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var database = await valkey.DatabaseAsync();
        await database.KeyDeleteAsync(Prefix + key);
    }

    // Nothing here slides: a value lives as long as it was given.
    public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

    public byte[]? Get(string key) => throw Blocking();

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw Blocking();

    public void Remove(string key) => throw Blocking();

    public void Refresh(string key) => throw Blocking();

    private static NotSupportedException Blocking() => new("The cache is only reached asynchronously.");
}
