using Microsoft.AspNetCore.Http;

namespace Frappe.Platform.Http;

/// <summary>An error, as every error response carries it.</summary>
/// <param name="Type">A URN that names the error code.</param>
/// <param name="Title">What happened, for a person, in the language of the request.</param>
/// <param name="Status">The HTTP status.</param>
/// <param name="Code">The stable code of the error, which a client decides by.</param>
/// <param name="Detail">What is wrong, always in English, for a developer. Never show it to a person, who reads the
/// title.</param>
/// <param name="TraceId">The trace of the request.</param>
public sealed record ProblemBody(string Type, string Title, int Status, string Code, string Detail, string TraceId)
{
    /// <summary>Declares that an endpoint may answer a status with a problem.</summary>
    public static ProducesResponseTypeMetadata Response(int status) =>
        new(status, typeof(ProblemBody), ["application/problem+json"]);
}
