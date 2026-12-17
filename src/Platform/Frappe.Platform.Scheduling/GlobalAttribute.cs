namespace Frappe.Platform.Scheduling;

/// <summary>Runs once with no tenant, in the Jobs host. For housekeeping only: it never touches business data.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GlobalAttribute : Attribute;
