using Frappe.Widgets.Application.Widgets.GetWidget;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class GetWidgetQueryService(WidgetsDbContext context) : IGetWidgetQueryService
{
    public async Task<WidgetResponse?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken)
    {
        var found = await context
            .Widgets.AsNoTracking()
            .Where(widget => widget.Id == widgetId)
            .Select(widget => new
            {
                Id = widget.Id.Value,
                Name = widget.Name.Value,
                widget.Status,
                widget.Calibration,
                widget.Version,
                Parts = widget
                    .Parts.Select(part => new WidgetResponse.Part(part.Id.Value, part.Name.Value, part.Quantity.Value))
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);
        return found is null
            ? null
            : new(found.Id, found.Name, Name(found.Status), Name(found.Calibration), found.Version, found.Parts);
    }

    private static string Name(WidgetStatus status) => status == WidgetStatus.Active ? "active" : "archived";

    private static string Name(WidgetCalibration calibration) =>
        calibration switch
        {
            WidgetCalibration.Running => "running",
            WidgetCalibration.Calibrated => "calibrated",
            _ => "none",
        };
}
