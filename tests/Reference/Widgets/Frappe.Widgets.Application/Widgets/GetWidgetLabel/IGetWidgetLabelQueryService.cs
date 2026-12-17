using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

internal interface IGetWidgetLabelQueryService
{
    Task<WidgetLabel?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken);
}
