using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.AddStop;

/// <summary>Loads where a food truck goes, and when.</summary>
[Permission(BranchPermissions.EditSchedule)]
internal sealed record AddStop(BranchId BranchId, Stop Stop, bool ConfirmsDistance) : ICommand<Result<ShownStop>>;
