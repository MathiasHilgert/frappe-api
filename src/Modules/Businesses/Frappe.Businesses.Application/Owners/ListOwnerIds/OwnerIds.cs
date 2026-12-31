using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Owners.ListOwnerIds;

/// <summary>Every owner of a business, the primary one first: there are a few, and no page to turn.</summary>
internal sealed record OwnerIds(IReadOnlyList<PersonId> People);
