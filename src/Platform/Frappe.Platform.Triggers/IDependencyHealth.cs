namespace Frappe.Platform.Triggers;

/// <summary>Whether a required dependency can be called right now, from its health check or circuit breaker.</summary>
public interface IDependencyHealth
{
    bool IsAvailable(Type port);
}
