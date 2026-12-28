namespace Frappe.Platform.Http;

/// <summary>An invalid request, with every invalid field.</summary>
/// <param name="Type">A URN that names the error code.</param>
/// <param name="Title">A short name of the kind of error, in the language of the request: the one text a person may be shown.</param>
/// <param name="Status">The HTTP status.</param>
/// <param name="Code">The stable code of the error; clients localize by it.</param>
/// <param name="Detail">What is wrong, always in English, for a developer. Never show it to a person: translate by the code.</param>
/// <param name="TraceId">The trace of the request.</param>
/// <param name="Errors">Every field that is wrong by itself. What only the platform knows, such as whether a type exists, is looked at once they are all right.</param>
public sealed record ValidationProblemBody(
    string Type,
    string Title,
    int Status,
    string Code,
    string Detail,
    string TraceId,
    IReadOnlyList<FieldProblem> Errors
);
