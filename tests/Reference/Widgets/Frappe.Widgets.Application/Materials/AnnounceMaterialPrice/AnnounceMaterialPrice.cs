using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Materials;

namespace Frappe.Widgets.Application.Materials.AnnounceMaterialPrice;

[System]
internal sealed record AnnounceMaterialPrice(MaterialCode Material, KiloPrice PerKilo) : ICommand<Result>;
