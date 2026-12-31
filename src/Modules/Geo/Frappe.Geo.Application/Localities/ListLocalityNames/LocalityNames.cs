namespace Frappe.Geo.Application.Localities.ListLocalityNames;

/// <summary>The ones there are, of a few that were asked for by their code: there is no page to turn.</summary>
internal sealed record LocalityNames(IReadOnlyList<LocalityReference> Localities);
