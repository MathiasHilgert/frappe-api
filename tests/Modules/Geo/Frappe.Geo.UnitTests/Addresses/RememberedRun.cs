using Frappe.Platform.Application.Abstractions;

namespace Frappe.Geo.UnitTests.Addresses;

/// <summary>What one run did already, as the platform remembers it.</summary>
internal sealed class RememberedRun : IOncePerRun
{
    private readonly Dictionary<string, object?> _done = new(StringComparer.Ordinal);

    public async ValueTask<T> RunAsync<T>(
        string name,
        Func<CancellationToken, ValueTask<T>> work,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(work);
        if (!_done.TryGetValue(name, out var before))
            _done[name] = before = await work(cancellationToken);

        return (T)before!;
    }
}
