using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Materials.ListMaterials;

internal sealed class ListMaterialsHandler(IListMaterialsQueryService materials, ICurrentLocale current)
    : IQueryHandler<ListMaterials, Result<OffsetPage<MaterialSummary>>>
{
    public async ValueTask<Result<OffsetPage<MaterialSummary>>> Handle(
        ListMaterials query,
        CancellationToken cancellationToken
    )
    {
        var total = await materials.CountAsync(cancellationToken);
        var fetched = await materials.ListAsync(query.Page.Skip, query.Page.PageSize, cancellationToken);
        MaterialSummary[] items =
        [
            .. fetched.Select(material => new MaterialSummary(material.Code, material.Name.For(current.Locale))),
        ];
        return OffsetPage.From(items, query.Page, total);
    }
}
