using Frappe.Media.Contracts.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Photos;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Photos.ShowPhoto.ShowPhoto;

namespace Frappe.Widgets.Presentation.Photos.ShowPhoto;

/// <summary>The pictures of every module arrive here, and only those of a widget are of this one.</summary>
[AlreadyHandled(WidgetErrors.NotFoundCode)]
internal sealed class ShowPhotoSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<PictureReadyV1>
{
    public async ValueTask<Result> Handle(IncomingMessage<PictureReadyV1> incoming, CancellationToken cancellationToken)
    {
        var photo = incoming.Payload;
        if (WidgetPhotos.WidgetOf(photo.UsedAs) is not { } widget)
            return Result.Success;

        WidgetPhoto ready = new(new(photo.PictureId), photo.LargeUrl, photo.SmallUrl);
        return await handler.Handle(new(widget, ready, new(photo.Revision)), cancellationToken);
    }
}
