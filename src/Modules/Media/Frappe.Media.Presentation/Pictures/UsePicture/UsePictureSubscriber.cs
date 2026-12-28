using Frappe.Media.Contracts.Commands;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Pictures.UsePicture.UsePicture;

namespace Frappe.Media.Presentation.Pictures.UsePicture;

internal sealed class UsePictureSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<UsePictureV1>
{
    public async ValueTask<Result> Handle(IncomingMessage<UsePictureV1> incoming, CancellationToken cancellationToken)
    {
        var use = PictureUse.Create(incoming.Payload.UsedAs);
        if (use.IsFailure)
            return use.Error;

        return await handler.Handle(
            new(
                new(incoming.Payload.PictureId),
                use.Value,
                new(incoming.Payload.Revision),
                incoming.Payload.WithInline
            ),
            cancellationToken
        );
    }
}
