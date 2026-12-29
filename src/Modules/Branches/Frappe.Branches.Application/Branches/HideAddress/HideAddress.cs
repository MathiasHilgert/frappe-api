using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.HideAddress;

/// <summary>Leaves others with the city of the branch and no more.</summary>
[Permission(BranchPermissions.Edit)]
internal sealed record HideAddress(BranchId BranchId) : ICommand<Result>;
