using Frappe.Widgets.Application.Materials.ListMaterials;
using Frappe.Widgets.Domain.Materials;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Materials;

internal sealed class ListMaterialsQueryService(WidgetsDbContext context) : IListMaterialsQueryService
{
    public async Task<IReadOnlyList<MaterialName>> ListAsync(int skip, int take, CancellationToken cancellationToken) =>
        await OnOffer()
            .OrderBy(material => material.Id)
            .Skip(skip)
            .Take(take)
            .Select(material => new MaterialName(material.Id.Value, material.Name))
            .ToListAsync(cancellationToken);

    public Task<long> CountAsync(CancellationToken cancellationToken) => OnOffer().LongCountAsync(cancellationToken);

    private IQueryable<Material> OnOffer() => context.Materials.AsNoTracking().Where(material => !material.IsRetired);
}
