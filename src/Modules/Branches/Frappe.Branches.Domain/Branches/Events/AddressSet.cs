using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>A branch in preparation has an address, or another one.</summary>
[Metric("branches.branch.address_set", Labels = [nameof(FoundBy)])]
internal sealed record AddressSet(BranchId BranchId, AddressSource FoundBy, DateTimeOffset SetAt) : IDomainEvent;
