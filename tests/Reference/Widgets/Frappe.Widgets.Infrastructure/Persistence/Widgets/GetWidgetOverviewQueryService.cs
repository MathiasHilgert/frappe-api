using Frappe.Widgets.Application.Widgets.GetWidgetOverview;
using Frappe.Widgets.Contracts;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class GetWidgetOverviewQueryService(WidgetsDbContext context) : IGetWidgetOverviewQueryService
{
    public Task<WidgetOverview?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken) =>
        context
            .Widgets.AsNoTracking()
            .Where(widget => widget.Id == widgetId)
            .Select(widget => new WidgetOverview(
                widget.Id.Value,
                widget.Name.Value,
                widget.Status == WidgetStatus.Active ? "active" : "archived",
                widget.Parts.Count
            ))
            .FirstOrDefaultAsync(cancellationToken);
}
