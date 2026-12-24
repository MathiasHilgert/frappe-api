using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.GetPhoto;

internal sealed class GetPhotoHandler(IGetPhotoQueryService photos, IBlobStore blobs, IAuditNote audit)
    : IQueryHandler<GetPhoto, Result<PhotoResponse>>
{
    public async ValueTask<Result<PhotoResponse>> Handle(GetPhoto query, CancellationToken cancellationToken)
    {
        if (await photos.GetAsync(query.WidgetId, cancellationToken) is not { } photoId)
            return WidgetErrors.PhotoNotFound(query.WidgetId);

        audit.About<Widget>(query.WidgetId.Value.ToString("D"));
        var download = await blobs.CreateDownloadAsync(WidgetPhotos.NameOf(query.WidgetId, photoId), cancellationToken);
        return new PhotoResponse(download.Url, download.ExpiresAt);
    }
}
