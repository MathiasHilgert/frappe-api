using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Widgets.GetWidgetOverview;

/// <summary>The query's result, unchanged: what was not found or is unavailable reaches the caller as it is.</summary>
internal sealed class WidgetsFacade(
    IQueryHandler<Application.Widgets.GetWidgetOverview.GetWidgetOverview, Result<WidgetOverview>> handler
) : IWidgetsFacade
{
    public ValueTask<Result<WidgetOverview>> GetOverviewAsync(Guid widgetId, CancellationToken cancellationToken) =>
        handler.Handle(new(new WidgetId(widgetId)), cancellationToken);
}
