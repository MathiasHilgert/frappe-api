using Frappe.Media.Application.Galleries.SettleGallery;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Galleries.SettleGallery.SettleGallery;

namespace Frappe.Media.Presentation.Galleries.SettleGallery;

internal sealed class GalleryChangedSubscriber(ICommandHandler<Command, Result> handler) : ISubscriber<GalleryChanged>
{
    public ValueTask<Result> Handle(IncomingMessage<GalleryChanged> incoming, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
