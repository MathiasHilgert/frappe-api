using Frappe.Media.Application.Galleries.SettleGallery;
using Frappe.Media.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Galleries.FollowBusiness;

internal sealed class FollowBusinessHandler(IGalleryRepository galleries, IMessageSender sender)
    : ICommandHandler<FollowBusiness, Result>
{
    public async ValueTask<Result> Handle(FollowBusiness command, CancellationToken cancellationToken)
    {
        var gallery = await galleries.HoldAsync(cancellationToken);
        if (gallery.Follow(command.Change, command.Revision))
            sender.Send(new GalleryChanged());

        return Result.Success;
    }
}
