using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.TakeBackLastDay;

/// <summary>A branch that was going to close goes on.</summary>
[Permission(BranchPermissions.Close)]
internal sealed record TakeBackLastDay(BranchId BranchId) : ICommand<Result>;
