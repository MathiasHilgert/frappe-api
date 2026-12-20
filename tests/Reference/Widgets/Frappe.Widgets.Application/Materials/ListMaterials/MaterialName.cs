using Frappe.Platform.Domain;

namespace Frappe.Widgets.Application.Materials.ListMaterials;

/// <summary>A material's name in every language, as it is stored.</summary>
internal sealed record MaterialName(string Code, LocalizedText Name);
