using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>What a branch that works is, or says of itself, changed. Only the newest one of a branch matters.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="ChangedAt">When.</param>
/// <param name="Branch">The branch as it is now, whole.</param>
[Event("branches.branch.changed")]
public sealed record BranchChangedV1(Guid BranchId, DateTimeOffset ChangedAt, BranchData Branch) : IIntegrationEvent;
