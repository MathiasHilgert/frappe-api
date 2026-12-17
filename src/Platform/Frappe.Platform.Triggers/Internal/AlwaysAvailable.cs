namespace Frappe.Platform.Triggers.Internal;

/// <summary>Reports every dependency as available. Replaced by the dependency model of the hosting defaults.</summary>
internal sealed class AlwaysAvailable : IDependencyHealth
{
    public bool IsAvailable(Type port) => true;
}
