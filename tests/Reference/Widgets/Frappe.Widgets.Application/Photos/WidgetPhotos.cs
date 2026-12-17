using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos;

internal static class WidgetPhotos
{
    public static readonly FeatureFlag Uploads = new("widgets.photo-uploads");

    public static BlobName NameOf(WidgetId widgetId, PhotoId photoId) =>
        BlobName.Of("widgets", "photos", widgetId.Value.ToString("D"), photoId.Value.ToString("D"));
}
