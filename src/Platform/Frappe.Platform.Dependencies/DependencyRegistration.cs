namespace Frappe.Platform.Dependencies;

/// <summary>A dependency an adapter declared: its name, what happens when it is down and the port it stands behind.</summary>
/// <param name="Name">The name shown by readiness, in lower case: <c>postgresql</c>, <c>nats</c>.</param>
/// <param name="Criticality">The effect on the host when it is down.</param>
/// <param name="Port">The port a message names with <c>[Requires&lt;T&gt;]</c>; none for a dependency of the platform itself.</param>
public sealed record DependencyRegistration(string Name, Criticality Criticality, Type? Port);
