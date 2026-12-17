namespace Frappe.Platform.Scheduling;

/// <summary>
/// Runs once for every active tenant, each in its own unit of work in the Worker: one tenant's failure does not
/// stop the others.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PerTenantAttribute : Attribute;
