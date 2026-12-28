using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.GetPhoto;

internal interface IGetPhotoQueryService
{
    /// <summary>The photo of a widget; none when it has none and none is being prepared.</summary>
    Task<PhotoResponse?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken);
}
