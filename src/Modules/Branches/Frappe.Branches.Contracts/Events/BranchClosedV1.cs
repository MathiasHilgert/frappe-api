using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>A branch was closed for good. A fact: every one of them is processed.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="ClosedAt">When.</param>
/// <param name="Branch">The branch as it is now, whole.</param>
[Event("branches.branch.closed")]
public sealed record BranchClosedV1(Guid BranchId, DateTimeOffset ClosedAt, BranchData Branch) : IIntegrationEvent;
