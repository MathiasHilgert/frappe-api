namespace Frappe.Geo.Application.Divisions;

/// <summary>
/// A division, as a place that is in it or under it names it: enough to show it without asking for it.
/// </summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Name">Its official name.</param>
/// <param name="Kind">Its level, one of those its country names.</param>
internal sealed record DivisionReference(string Code, string Name, string Kind);
