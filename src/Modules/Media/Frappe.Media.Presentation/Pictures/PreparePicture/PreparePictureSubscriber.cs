using Frappe.Media.Application.Pictures.PreparePicture;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Pictures.PreparePicture.PreparePicture;

namespace Frappe.Media.Presentation.Pictures.PreparePicture;

/// <summary>A hundred that arrive together go four at a time, so mails and texts are not held up.</summary>
[AtOnce(4)]
[RetryOn(PictureErrors.NotPreparedCode)]
internal sealed class PreparePictureSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<PictureToPrepare>
{
    public ValueTask<Result> Handle(IncomingMessage<PictureToPrepare> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new(incoming.Payload.PictureId), new(incoming.Payload.Revision)), cancellationToken);
}
