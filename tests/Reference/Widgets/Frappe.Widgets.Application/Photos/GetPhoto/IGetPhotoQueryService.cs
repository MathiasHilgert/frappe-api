using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.GetPhoto;

internal interface IGetPhotoQueryService
{
    Task<PhotoId?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken);
}
