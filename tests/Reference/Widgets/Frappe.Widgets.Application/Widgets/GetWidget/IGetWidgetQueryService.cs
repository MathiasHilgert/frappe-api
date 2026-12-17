using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidget;

internal interface IGetWidgetQueryService
{
    Task<WidgetResponse?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken);
}
