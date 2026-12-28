using Frappe.Widgets.Application.Photos.GetPhoto;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class GetPhotoQueryService(WidgetsDbContext context) : IGetPhotoQueryService
{
    public Task<PhotoResponse?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken) =>
        context
            .Widgets.AsNoTracking()
            .Where(widget => widget.Id == widgetId && (widget.Photo != null || widget.NextPhoto != null))
            .Select(widget => new PhotoResponse(widget.PhotoLargeUrl, widget.PhotoSmallUrl, widget.NextPhoto != null))
            .FirstOrDefaultAsync(cancellationToken);
}
