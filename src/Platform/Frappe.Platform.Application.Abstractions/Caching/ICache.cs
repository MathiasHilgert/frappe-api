namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>
/// A cache shared by every replica. It only ever makes things faster: when it is down, values are created again.
/// A cached value is a copy that can be as old as its lifetime, so nothing that guards a decision, like a version
/// or a balance, is read from it, and neither is personal data, which the cache does not encrypt.
/// </summary>
public interface ICache
{
    /// <summary>
    /// Returns the cached value, or creates and keeps it. Concurrent callers share one creation. The work of
    /// a tenant reads a global value and never keeps one: what it creates may be the tenant's, so it is for that
    /// caller alone.
    /// </summary>
    /// <typeparam name="T">An immutable type that survives JSON. Every caller may get the same instance.</typeparam>
    /// <param name="key">The key, from <see cref="CacheKeys"/>.</param>
    /// <param name="create">Reads the value from where it is true. Nothing is kept when it throws.</param>
    /// <param name="lifetime">How old a copy can get if nothing invalidates it.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<T> GetOrCreateAsync<T>(
        CacheKey key,
        Func<CancellationToken, ValueTask<T>> create,
        TimeSpan lifetime,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Drops a value in every replica. Inside a unit of work this happens once it commits, and not at all if it
    /// rolls back: dropping it earlier would let a reader cache the old value again.
    /// </summary>
    ValueTask InvalidateAsync(CacheKey key, CancellationToken cancellationToken);
}
