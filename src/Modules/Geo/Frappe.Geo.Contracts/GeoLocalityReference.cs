namespace Frappe.Geo.Contracts;

/// <summary>A locality, as a place that is a piece of it names it: enough to show it without asking for it.</summary>
/// <param name="Code">The country, a hyphen and its official code.</param>
/// <param name="Name">Its official name.</param>
public sealed record GeoLocalityReference(string Code, string Name);
