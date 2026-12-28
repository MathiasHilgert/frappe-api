using Frappe.Media.Contracts.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Photos;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Photos.RefusePhoto.RefusePhoto;

namespace Frappe.Widgets.Presentation.Photos.RefusePhoto;

/// <summary>The pictures of every module arrive here, and only those of a widget are of this one.</summary>
[AlreadyHandled(WidgetErrors.NotFoundCode)]
internal sealed class RefusePhotoSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<PictureRefusedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<PictureRefusedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var photo = incoming.Payload;
        if (WidgetPhotos.WidgetOf(photo.UsedAs) is not { } widget)
            return Result.Success;

        return await handler.Handle(new(widget, new(photo.PictureId), new(photo.Revision)), cancellationToken);
    }
}
