using Frappe.Widgets.Application.Widgets.GetDescription;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class GetDescriptionQueryService(WidgetsDbContext context) : IGetDescriptionQueryService
{
    public Task<WidgetDescription?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken) =>
        context
            .Widgets.AsNoTracking()
            .Where(widget => widget.Id == widgetId)
            .Select(widget => new WidgetDescription(widget.Description, widget.Version))
            .FirstOrDefaultAsync(cancellationToken);
}
