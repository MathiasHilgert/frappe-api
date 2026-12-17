using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Materials;

namespace Frappe.Widgets.Application.Materials.RepriceMaterial;

/// <summary>Run by the platform, in no tenant: the price is the same for every business.</summary>
[System]
internal sealed record RepriceMaterial(MaterialCode Material, KiloPrice PerKilo) : ICommand<Result>;
