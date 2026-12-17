using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.AttachPhoto;

/// <summary>An upload never passes through the platform, so this is where it learns that there was one.</summary>
internal sealed class AttachPhotoHandler(IWidgetRepository widgets, IBlobStore blobs)
    : ICommandHandler<AttachPhoto, Result>
{
    public async ValueTask<Result> Handle(AttachPhoto command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var photo = WidgetPhotos.NameOf(command.WidgetId, command.PhotoId);
        if (await blobs.FindAsync(photo, cancellationToken) is null)
            return WidgetErrors.PhotoNotUploaded;

        return widget.AttachPhoto(command.PhotoId);
    }
}
