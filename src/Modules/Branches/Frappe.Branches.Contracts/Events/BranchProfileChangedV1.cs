using Frappe.Branches.Contracts.Data;
using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// What a branch that works tells of itself changed, or it was just put in service. Only the newest one of a branch
/// matters.
/// </summary>
/// <param name="BranchId">The branch.</param>
/// <param name="ChangedAt">When.</param>
/// <param name="Profile">What it tells of itself now, whole.</param>
[Event("branches.branch_profile.changed")]
public sealed record BranchProfileChangedV1(Guid BranchId, DateTimeOffset ChangedAt, BranchProfileData Profile)
    : IIntegrationEvent;
