using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Widgets.ListWidgetsInventory;

internal sealed class ListWidgetsInventoryHandler(IListWidgetsInventoryQueryService widgets)
    : IQueryHandler<ListWidgetsInventory, Result<OffsetPage<WidgetsInventoryItem>>>
{
    public async ValueTask<Result<OffsetPage<WidgetsInventoryItem>>> Handle(
        ListWidgetsInventory query,
        CancellationToken cancellationToken
    )
    {
        var total = await widgets.CountAsync(query.Status, cancellationToken);
        var fetched = await widgets.ListAsync(
            query.Status,
            query.Order,
            query.Page.Skip,
            query.Page.PageSize,
            cancellationToken
        );
        return OffsetPage.From(fetched, query.Page, total);
    }
}
