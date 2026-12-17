using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Photos.RequestPhotoUpload.RequestPhotoUpload;

namespace Frappe.Widgets.Presentation.Photos.RequestPhotoUpload;

/// <summary>The file a client is about to upload.</summary>
/// <param name="ContentType">Its media type: <c>image/png</c>.</param>
/// <param name="Length">Its exact size in bytes.</param>
internal sealed record RequestPhotoUploadRequest(string ContentType, long Length)
{
    public Result<Command> ToCommand(WidgetId widgetId)
    {
        var v = new RequestValidator();
        var format = v.Field("contentType", PhotoFormat.Create(ContentType, Length));
        return v.Build(() => new Command(widgetId, format));
    }
}
