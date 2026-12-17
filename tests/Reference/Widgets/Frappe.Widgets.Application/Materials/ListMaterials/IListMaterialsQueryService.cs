namespace Frappe.Widgets.Application.Materials.ListMaterials;

internal interface IListMaterialsQueryService
{
    /// <summary>At most <paramref name="take"/> materials on offer by code, after the first <paramref name="skip"/>.</summary>
    Task<IReadOnlyList<MaterialName>> ListAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>How many are on offer, on every page.</summary>
    Task<long> CountAsync(CancellationToken cancellationToken);
}
