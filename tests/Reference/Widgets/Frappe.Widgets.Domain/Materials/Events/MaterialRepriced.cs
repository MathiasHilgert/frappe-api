using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Materials.Events;

internal sealed record MaterialRepriced(MaterialCode Material, decimal PerKilo) : IDomainEvent;
