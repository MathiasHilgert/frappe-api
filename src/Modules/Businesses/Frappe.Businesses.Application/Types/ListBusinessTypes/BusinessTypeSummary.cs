namespace Frappe.Businesses.Application.Types.ListBusinessTypes;

/// <summary>A type of business to choose.</summary>
/// <param name="Code">What a business says it is. It never changes.</param>
/// <param name="Name">Its name, in the language of whoever reads.</param>
/// <param name="Description">What makes somebody choose it, in the same language.</param>
internal sealed record BusinessTypeSummary(string Code, string Name, string Description);
