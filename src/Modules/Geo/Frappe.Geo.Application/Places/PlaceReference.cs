namespace Frappe.Geo.Application.Places;

/// <summary>
/// A country or a division, as whatever is in it, under it or of it names it: enough to show it without asking for it.
/// </summary>
/// <param name="Code">The code of the country, or of the division.</param>
/// <param name="Name">The name of the country in the language of the request, or the official name of the division.</param>
/// <param name="Kind">What it is: a country, or the level of the division.</param>
internal sealed record PlaceReference(string Code, string Name, PlaceKind Kind);
