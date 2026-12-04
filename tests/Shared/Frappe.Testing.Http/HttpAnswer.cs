namespace Frappe.Testing.Http;

/// <summary>What an endpoint answered.</summary>
/// <param name="Status">The status code.</param>
/// <param name="Body">The body, as text; empty when there is none.</param>
/// <param name="Location">The <c>Location</c> header, when the endpoint set one.</param>
public sealed record HttpAnswer(int Status, string Body, string? Location);
