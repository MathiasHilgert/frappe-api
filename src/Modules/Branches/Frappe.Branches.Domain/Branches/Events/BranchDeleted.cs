using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches.Events;

/// <summary>One that never worked is gone, with everything of it.</summary>
internal sealed record BranchDeleted(BranchId BranchId, DateTimeOffset DeletedAt) : IDomainEvent;
