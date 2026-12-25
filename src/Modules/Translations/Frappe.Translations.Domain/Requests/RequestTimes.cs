namespace Frappe.Translations.Domain.Requests;

/// <summary>The times of a request.</summary>
/// <param name="Quiet">How long a text stays without a change before it is translated.</param>
/// <param name="Life">How long it is asked for, while nobody answers.</param>
/// <param name="Lease">How long a language is of who took it.</param>
internal sealed record RequestTimes(TimeSpan Quiet, TimeSpan Life, TimeSpan Lease);
