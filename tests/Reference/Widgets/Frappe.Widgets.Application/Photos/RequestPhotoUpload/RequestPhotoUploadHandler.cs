using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.RequestPhotoUpload;

internal sealed class RequestPhotoUploadHandler(IWidgetRepository widgets, IFeatureFlags features, IBlobStore blobs)
    : ICommandHandler<RequestPhotoUpload, Result<PhotoUploadResponse>>
{
    public async ValueTask<Result<PhotoUploadResponse>> Handle(
        RequestPhotoUpload command,
        CancellationToken cancellationToken
    )
    {
        if (!await features.IsEnabledAsync(WidgetPhotos.Uploads, cancellationToken))
            return WidgetErrors.PhotoUploadsOff;

        if (await widgets.GetAsync(command.WidgetId, cancellationToken) is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var photoId = PhotoId.New();
        var upload = await blobs.CreateUploadAsync(
            WidgetPhotos.NameOf(command.WidgetId, photoId),
            command.Format.ContentType,
            command.Format.Length,
            cancellationToken
        );
        return new PhotoUploadResponse(photoId.Value, upload.Url, upload.Headers, upload.ExpiresAt);
    }
}
