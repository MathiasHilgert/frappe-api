using Frappe.Platform.Triggers;

namespace Frappe.Platform.Dependencies.Internal;

/// <summary>Answers the pipeline's required-dependencies step from the last health check of each dependency.</summary>
internal sealed class KnownDependencyHealth(IEnumerable<DependencyRegistration> registrations, DependencyStatus status)
    : IDependencyHealth
{
    private readonly ILookup<Type, string> _names = registrations
        .Where(registration => registration.Port is not null)
        .ToLookup(registration => registration.Port!, registration => registration.Name);

    public bool IsAvailable(Type port) => _names[port].All(status.IsAvailable);
}
