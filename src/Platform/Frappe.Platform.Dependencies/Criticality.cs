namespace Frappe.Platform.Dependencies;

/// <summary>What the platform does when a dependency is down.</summary>
public enum Criticality
{
    /// <summary>The host cannot work without it: readiness is unhealthy and traffic stops arriving.</summary>
    Critical = 0,

    /// <summary>Readiness reports degraded and the host keeps receiving traffic; messages that require it fail fast.</summary>
    Degradable = 1,

    /// <summary>No effect on readiness; callers fall back.</summary>
    Optional = 2,
}
