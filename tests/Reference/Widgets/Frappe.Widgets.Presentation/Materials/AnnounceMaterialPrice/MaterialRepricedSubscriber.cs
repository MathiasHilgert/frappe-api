using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Materials;
using Command = Frappe.Widgets.Application.Materials.AnnounceMaterialPrice.AnnounceMaterialPrice;

namespace Frappe.Widgets.Presentation.Materials.AnnounceMaterialPrice;

/// <summary>The event is global, so this runs in no tenant and can change only global tables.</summary>
internal sealed class MaterialRepricedSubscriber(ICommandHandler<Command, Result> handler)
    : ISubscriber<MaterialRepricedV1>
{
    public async ValueTask<Result> Handle(
        IncomingMessage<MaterialRepricedV1> incoming,
        CancellationToken cancellationToken
    )
    {
        var price = KiloPrice.Create(incoming.Payload.PerKilo);
        if (price.IsFailure)
            return price.Error;

        return await handler.Handle(new(new(incoming.Payload.Material), price.Value), cancellationToken);
    }
}
