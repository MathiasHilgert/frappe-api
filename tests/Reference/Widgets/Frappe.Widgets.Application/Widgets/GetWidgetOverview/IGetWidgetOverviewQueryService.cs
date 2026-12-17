using Frappe.Widgets.Contracts;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetOverview;

internal interface IGetWidgetOverviewQueryService
{
    Task<WidgetOverview?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken);
}
