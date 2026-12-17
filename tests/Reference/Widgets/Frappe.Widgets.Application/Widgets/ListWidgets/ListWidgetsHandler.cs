using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Widgets.ListWidgets;

internal sealed class ListWidgetsHandler(IListWidgetsQueryService widgets)
    : IQueryHandler<ListWidgets, Result<CursorPage<WidgetSummary>>>
{
    public async ValueTask<Result<CursorPage<WidgetSummary>>> Handle(
        ListWidgets query,
        CancellationToken cancellationToken
    )
    {
        var fetched = await widgets.ListAsync(
            query.Status,
            query.Page.After,
            query.NewestFirst,
            query.Page.Fetch,
            cancellationToken
        );
        return CursorPage.From(fetched, query.Page, widget => widget.Id);
    }
}
