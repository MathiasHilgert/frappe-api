using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Materials;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Materials;

internal sealed class MaterialPriceRepository(WidgetsDbContext context) : IMaterialPriceRepository
{
    public Task<MaterialPrice?> GetAsync(MaterialCode material, CancellationToken cancellationToken) =>
        context.MaterialPrices.FirstOrDefaultAsync(price => price.Id == material, cancellationToken);

    public void Add(MaterialPrice price) => context.MaterialPrices.Add(price);
}
