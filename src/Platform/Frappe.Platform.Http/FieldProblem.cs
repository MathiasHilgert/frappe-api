namespace Frappe.Platform.Http;

/// <summary>One invalid field of a request.</summary>
/// <param name="Field">The path of the field in the request: <c>lines[2].quantity</c>.</param>
/// <param name="Code">The stable code of the error.</param>
/// <param name="Detail">What is wrong, for a developer.</param>
public sealed record FieldProblem(string Field, string Code, string Detail);
