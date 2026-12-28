using Frappe.Media.Contracts.Events;
using Frappe.Media.Domain.Pictures.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Media.Application.Pictures.PreparePicture;

internal sealed class PictureRefusedPublisher : IPublisher<PictureRefused, PictureRefusedV1>
{
    public PictureRefusedV1 Map(PictureRefused domainEvent) =>
        new(
            domainEvent.PictureId.Value,
            domainEvent.UsedAs.Value,
            domainEvent.Revision.Value,
            domainEvent.Reason.Told()
        );
}
