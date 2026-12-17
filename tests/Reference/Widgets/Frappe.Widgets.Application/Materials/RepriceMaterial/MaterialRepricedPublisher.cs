using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Contracts.Events;
using Frappe.Widgets.Domain.Materials.Events;

namespace Frappe.Widgets.Application.Materials.RepriceMaterial;

internal sealed class MaterialRepricedPublisher : IPublisher<MaterialRepriced, MaterialRepricedV1>
{
    public MaterialRepricedV1 Map(MaterialRepriced domainEvent) => new(domainEvent.Material.Value, domainEvent.PerKilo);
}
