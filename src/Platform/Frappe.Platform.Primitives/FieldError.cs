namespace Frappe.Platform.Primitives;

/// <summary>One invalid field of a request, addressed by its path (for example <c>lines[2].quantity</c>).</summary>
public sealed record FieldError(string Field, string Code, string Detail);
