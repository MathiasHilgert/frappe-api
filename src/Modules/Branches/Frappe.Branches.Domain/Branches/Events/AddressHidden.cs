using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>Others see the city of the branch from now on, and no more.</summary>
internal sealed record AddressHidden(BranchId BranchId, DateTimeOffset HiddenAt) : IDomainEvent;
