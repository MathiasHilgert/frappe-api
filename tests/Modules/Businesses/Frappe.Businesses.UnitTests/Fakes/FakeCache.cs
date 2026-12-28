using Frappe.Platform.Application.Abstractions.Caching;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>A cache that remembers nothing, and says what it was told to forget.</summary>
internal sealed class FakeCache : ICache
{
    public List<CacheKey> Forgotten { get; } = [];

    public ValueTask<T> GetOrCreateAsync<T>(
        CacheKey key,
        Func<CancellationToken, ValueTask<T>> create,
        TimeSpan lifetime,
        CancellationToken cancellationToken
    ) => create(cancellationToken);

    public ValueTask InvalidateAsync(CacheKey key, CancellationToken cancellationToken)
    {
        Forgotten.Add(key);
        return ValueTask.CompletedTask;
    }
}
