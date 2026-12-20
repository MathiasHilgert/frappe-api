using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>A material costs something else. It is about no business: the event travels with no tenant.</summary>
[Event("widgets.material.repriced", IsGlobal = true)]
public sealed record MaterialRepricedV1(string Material, decimal PerKilo) : IIntegrationEvent;
