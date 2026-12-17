namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Marks a gateway method whose effect cannot be rolled back. It is never called inside a unit of work.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class SideEffectAttribute : Attribute;
