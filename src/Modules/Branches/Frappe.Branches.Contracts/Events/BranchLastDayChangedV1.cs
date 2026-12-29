using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>A branch has a last day, another one, or none any more. A fact: every one of them is processed.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="ChangedAt">When.</param>
/// <param name="Branch">The branch as it is now, whole.</param>
[Event("branches.branch.last_day_changed")]
public sealed record BranchLastDayChangedV1(Guid BranchId, DateTimeOffset ChangedAt, BranchData Branch)
    : IIntegrationEvent;
