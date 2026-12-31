namespace Frappe.Platform.Http;

/// <summary>
/// Declares the value object a request property maps to. The OpenAPI schema reads that value object's limit
/// constants (<c>Min</c>, <c>Max</c>, <c>MinLength</c>, <c>MaxLength</c>), so the document shows the limits <c>Create</c>
/// enforces, and <c>Format</c>, the one of JSON Schema that its text has.
/// </summary>
/// <typeparam name="T">The value object.</typeparam>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, Inherited = false)]
public sealed class MapsToAttribute<T> : Attribute;
