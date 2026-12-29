using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>A branch was put in service. A fact: every one of them is processed.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="LaunchedAt">When.</param>
/// <param name="Branch">The branch as it is now, whole.</param>
[Event("branches.branch.launched")]
public sealed record BranchLaunchedV1(Guid BranchId, DateTimeOffset LaunchedAt, BranchData Branch) : IIntegrationEvent;
