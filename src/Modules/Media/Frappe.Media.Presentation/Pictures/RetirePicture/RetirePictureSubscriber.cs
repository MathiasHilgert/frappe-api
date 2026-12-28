using Frappe.Media.Contracts.Commands;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Pictures.RetirePicture.RetirePicture;

namespace Frappe.Media.Presentation.Pictures.RetirePicture;

internal sealed class RetirePictureSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<RetirePictureV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<RetirePictureV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var use = PictureUse.Create(incoming.Payload.UsedAs);
        if (use.IsFailure)
            return use.Error;

        return await handler.Handle(
            new(new(incoming.Payload.PictureId), use.Value, new(incoming.Payload.Revision)),
            cancellationToken
        );
    }
}
