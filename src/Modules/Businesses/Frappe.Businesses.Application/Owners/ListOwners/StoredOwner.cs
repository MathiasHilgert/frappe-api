using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Owners.ListOwners;

internal sealed record StoredOwner(PersonId PersonId, OwnerRole Role, DateTimeOffset Since);
