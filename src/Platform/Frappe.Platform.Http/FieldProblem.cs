namespace Frappe.Platform.Http;

/// <summary>One invalid field of a request.</summary>
/// <param name="Field">The path of the field in the request: <c>lines[2].quantity</c>.</param>
/// <param name="Code">The stable code of the error.</param>
/// <param name="Title">What is wrong, for whoever filled it in, in their language.</param>
/// <param name="Detail">What is wrong, for a developer.</param>
public sealed record FieldProblem(string Field, string Code, string Title, string Detail)
{
    /// <summary>One that is about to be answered: the host writes its title, in the language of the request.</summary>
    public static FieldProblem Of(string field, string code, string detail) => new(field, code, string.Empty, detail);
}
