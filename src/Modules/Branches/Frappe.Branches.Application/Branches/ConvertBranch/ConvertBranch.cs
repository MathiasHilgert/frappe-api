using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ConvertBranch;

/// <summary>
/// Makes a food truck of a branch, or of a food truck another branch, with what it needs from then on. It may leave it
/// somewhere else, so the person proves again who they are, as for a move.
/// </summary>
/// <param name="BranchId">The branch.</param>
/// <param name="Type">What it is from now on.</param>
/// <param name="ExpectedScheduleVersion">The schedule that whoever asks saw: a stop is never lost without being
/// told.</param>
/// <param name="FirstStop">Where a food truck begins to go.</param>
/// <param name="Address">Where what stops being one is.</param>
/// <param name="Locality">The city of that address.</param>
/// <param name="Hours">When what stops being one opens.</param>
/// <param name="ConfirmsDistance">Whether it is right that the point is far from the city.</param>
/// <param name="Confirms">Whether it is right to lose what does not come back: its place and its hours, or the stops it
/// still goes to.</param>
[Permission(BranchPermissions.Relocate), StepUp]
[VersionOf<Branch>]
internal sealed record ConvertBranch(
    BranchId BranchId,
    BranchTypeCode Type,
    ScheduleVersion ExpectedScheduleVersion,
    Stop? FirstStop,
    Address? Address,
    LocalityCode? Locality,
    Hours? Hours,
    bool ConfirmsDistance,
    bool Confirms
) : ICommand<Result>;
