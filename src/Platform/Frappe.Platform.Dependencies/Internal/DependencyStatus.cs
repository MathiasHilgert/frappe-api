using System.Collections.Concurrent;

namespace Frappe.Platform.Dependencies.Internal;

/// <summary>What the last health check of each dependency found. A dependency never checked counts as available.</summary>
internal sealed class DependencyStatus
{
    private readonly ConcurrentDictionary<string, bool> _available = new(StringComparer.Ordinal);

    public bool IsAvailable(string name) => _available.GetValueOrDefault(name, defaultValue: true);

    public void Record(string name, bool available) => _available[name] = available;
}
