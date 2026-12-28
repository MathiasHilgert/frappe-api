using Frappe.Media.Application.Ports;
using Frappe.Media.Contracts.Events;
using Frappe.Media.Domain.Pictures.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Media.Application.Pictures.PreparePicture;

internal sealed class PictureReadyPublisher(IPictureAddresses addresses) : IPublisher<PictureReady, PictureReadyV1>
{
    public PictureReadyV1 Map(PictureReady domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var seen = addresses.Of(domainEvent.PictureId);
        return new(
            domainEvent.PictureId.Value,
            domainEvent.UsedAs.Value,
            domainEvent.Revision.Value,
            seen.Large,
            seen.Small,
            domainEvent.Inline
        );
    }
}
