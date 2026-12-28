using Frappe.Media.Application.Pictures.GiveUpPicture;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Pictures.GiveUpPicture.GiveUpPicture;

namespace Frappe.Media.Presentation.Pictures.GiveUpPicture;

internal sealed class PictureIsLateSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<PictureIsLate>
{
    public ValueTask<Result> Handle(IncomingMessage<PictureIsLate> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(new(incoming.Payload.PictureId), new(incoming.Payload.Revision)), cancellationToken);
}
