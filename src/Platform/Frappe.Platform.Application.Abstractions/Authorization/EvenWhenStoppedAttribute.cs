namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Whoever may do it may also while their tenant is stopped and only looked at. It is for what protects a person, such
/// as taking from the sight of others where they live, and for nothing that makes the tenant work.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EvenWhenStoppedAttribute : Attribute;
