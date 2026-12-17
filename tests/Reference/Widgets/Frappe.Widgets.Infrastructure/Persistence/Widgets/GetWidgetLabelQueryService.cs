using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class GetWidgetLabelQueryService(WidgetsDbContext context) : IGetWidgetLabelQueryService
{
    public Task<WidgetLabel?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken) =>
        context
            .Widgets.AsNoTracking()
            .Where(widget => widget.Id == widgetId)
            .Select(widget => new WidgetLabel(widget.Name.Value, widget.Description))
            .FirstOrDefaultAsync(cancellationToken);
}
