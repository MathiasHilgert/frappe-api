using Frappe.Widgets.Domain.Materials;

namespace Frappe.Widgets.Application.Ports;

internal interface IMaterialPriceRepository
{
    Task<MaterialPrice?> GetAsync(MaterialCode material, CancellationToken cancellationToken);

    void Add(MaterialPrice price);
}
