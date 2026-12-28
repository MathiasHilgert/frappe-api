namespace Frappe.Platform.Application.Abstractions;

/// <summary>The <c>Idempotency-Key</c> of a request.</summary>
/// <param name="Value">What the caller chose.</param>
/// <param name="RequestHash">Tells the same request sent again from another one with the same key.</param>
public sealed record RequestKey(string Value, string RequestHash);
