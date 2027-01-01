using Frappe.Branches.Contracts.Data;

namespace Frappe.Branches.Contracts;

/// <summary>A branch as it is now, with what its events would carry.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="BranchVersion">The version of what it is: the one in the envelope of its events.</param>
/// <param name="Branch">What it is.</param>
/// <param name="ProfileVersion">The version of what it tells of itself, which changes apart.</param>
/// <param name="Profile">What it tells of itself.</param>
/// <param name="ScheduleVersion">The version of its time, which changes apart.</param>
/// <param name="Schedule">Everything loaded about its time.</param>
public sealed record BranchSnapshot(
    Guid BranchId,
    long BranchVersion,
    BranchData Branch,
    long ProfileVersion,
    BranchProfileData Profile,
    long ScheduleVersion,
    ScheduleData Schedule
);
