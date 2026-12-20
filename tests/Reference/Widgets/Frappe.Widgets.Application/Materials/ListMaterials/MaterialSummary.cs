namespace Frappe.Widgets.Application.Materials.ListMaterials;

/// <summary>A material as a list shows it.</summary>
/// <param name="Code">The code other modules store.</param>
/// <param name="Name">Its name in the language of the request.</param>
internal sealed record MaterialSummary(string Code, string Name);
