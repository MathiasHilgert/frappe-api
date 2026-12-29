using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>An address that was hidden is seen by everybody from now on.</summary>
internal sealed record AddressPublished(BranchId BranchId, DateTimeOffset PublishedAt) : IDomainEvent;
