using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Contracts;

/// <summary>What other modules may read of widgets, synchronously. Changes are asked for with a command.</summary>
public interface IWidgetsFacade
{
    ValueTask<Result<WidgetOverview>> GetOverviewAsync(Guid widgetId, CancellationToken cancellationToken);
}
