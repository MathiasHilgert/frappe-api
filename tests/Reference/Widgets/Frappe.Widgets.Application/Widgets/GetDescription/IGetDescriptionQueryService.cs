using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetDescription;

internal interface IGetDescriptionQueryService
{
    Task<WidgetDescription?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken);
}
