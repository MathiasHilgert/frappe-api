using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions.Caching;

namespace Frappe.Translations.UnitTests.Texts;

internal sealed class FakeMemory : IContentMemory
{
    private readonly ConcurrentDictionary<ContentKey, object> _values = new();

    public TimeSpan? Lifetime { get; private set; }

    public ValueTask<T?> RecallAsync<T>(ContentKey key, CancellationToken cancellationToken)
        where T : class => ValueTask.FromResult(_values.GetValueOrDefault(key) as T);

    public ValueTask RememberAsync<T>(ContentKey key, T value, TimeSpan lifetime, CancellationToken cancellationToken)
        where T : class
    {
        _values[key] = value;
        Lifetime = lifetime;
        return ValueTask.CompletedTask;
    }
}
