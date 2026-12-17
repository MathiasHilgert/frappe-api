namespace Frappe.Geo.Contracts;

/// <summary>
/// A division, as a place that is in it or under it names it: enough to show it without asking for it.
/// </summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Kind">Its level, one of those its country names.</param>
public sealed record GeoDivisionReference(string Code, string Name, string Kind);
