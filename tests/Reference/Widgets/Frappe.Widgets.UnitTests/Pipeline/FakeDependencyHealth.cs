using Frappe.Platform.Triggers;

namespace Frappe.Widgets.UnitTests.Pipeline;

internal sealed class FakeDependencyHealth : IDependencyHealth
{
    public HashSet<Type> Down { get; } = [];

    public bool IsAvailable(Type port) => !Down.Contains(port);
}
