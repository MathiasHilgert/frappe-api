using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidget;

internal sealed class GetWidgetHandler(IGetWidgetQueryService widgets)
    : IQueryHandler<GetWidget, Result<WidgetResponse>>
{
    public async ValueTask<Result<WidgetResponse>> Handle(GetWidget query, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(query.WidgetId, cancellationToken);
        return widget is null ? WidgetErrors.NotFound(query.WidgetId) : widget;
    }
}
