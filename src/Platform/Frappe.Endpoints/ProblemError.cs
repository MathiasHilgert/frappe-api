namespace Frappe.Endpoints;

/// <summary>One error of a failed result, as the <c>errors</c> extension of the problem details carries it.</summary>
/// <param name="Code">The error code (<c>orders.order.closed</c>): what a client switches on and translates.</param>
/// <param name="Parameters">The values of the error, by name.</param>
public sealed record ProblemError(string Code, IReadOnlyDictionary<string, object?> Parameters);
