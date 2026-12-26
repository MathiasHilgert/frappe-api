namespace Frappe.Platform.Dependencies;

/// <summary>
/// What the platform does when a dependency is down. One that does not answer in two seconds is down: the probe of a
/// container waits three.
/// </summary>
public enum Criticality
{
    /// <summary>The host cannot work without it: readiness is unhealthy and traffic stops arriving.</summary>
    Critical = 0,

    /// <summary>Readiness reports degraded and the host keeps receiving traffic; messages that require it fail fast.</summary>
    Degradable = 1,

    /// <summary>No effect on readiness, which waits a second for it and not more; callers fall back.</summary>
    Optional = 2,
}
