namespace Frappe.Platform.Domain;

/// <summary>
/// Marks the property a person would call an aggregate by, which the audit copies into each entry: a year later the thing
/// may be gone. With no mark it is the property called <c>Name</c>. One that is personal or secret is never copied.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class AuditNameAttribute : Attribute;
