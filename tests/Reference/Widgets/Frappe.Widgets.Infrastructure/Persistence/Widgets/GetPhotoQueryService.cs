using Frappe.Widgets.Application.Photos.GetPhoto;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class GetPhotoQueryService(WidgetsDbContext context) : IGetPhotoQueryService
{
    public Task<PhotoId?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken) =>
        context
            .Widgets.AsNoTracking()
            .Where(widget => widget.Id == widgetId)
            .Select(widget => widget.Photo)
            .FirstOrDefaultAsync(cancellationToken);
}
