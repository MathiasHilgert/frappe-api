using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.PublishStop;

/// <summary>
/// Shows everybody the place of a stop that was hidden, which may be a home. The person proves again who they are.
/// </summary>
[Permission(BranchPermissions.EditSchedule), StepUp]
[VersionOf<Schedule>]
internal sealed record PublishStop(BranchId BranchId, StopId StopId) : ICommand<Result>;
