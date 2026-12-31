using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.HideAddress;

/// <summary>
/// Leaves others with the city of the branch and no more. Nothing ever stops it: it may be somebody's home.
/// </summary>
[Permission(BranchPermissions.Edit), EvenWhenStopped]
internal sealed record HideAddress(BranchId BranchId) : ICommand<Result>;
