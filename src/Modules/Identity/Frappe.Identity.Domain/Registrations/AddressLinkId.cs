using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Registrations;

/// <summary>A link that another module sent to an address. What it was for is of that module.</summary>
internal readonly record struct AddressLinkId(Guid Value) : IValueObject<Guid>;
