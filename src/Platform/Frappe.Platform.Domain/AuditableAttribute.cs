namespace Frappe.Platform.Domain;

/// <summary>
/// Says that the audit may keep the value of a plain text. Without it nobody knows what a text holds, so it is hidden. A
/// value object says it by itself.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class AuditableAttribute : Attribute;
