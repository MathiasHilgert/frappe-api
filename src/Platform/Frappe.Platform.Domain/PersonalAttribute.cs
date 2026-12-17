namespace Frappe.Platform.Domain;

/// <summary>
/// Marks a value object as personal data. Infrastructure encrypts it per column and redacts it from logs,
/// traces and problem details.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class PersonalAttribute : Attribute;
