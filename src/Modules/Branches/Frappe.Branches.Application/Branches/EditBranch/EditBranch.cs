using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.EditBranch;

/// <summary>Changes what a branch is, all at once and only what is said.</summary>
[Permission(BranchPermissions.Edit)]
[VersionOf<Branch>]
internal sealed record EditBranch(BranchId BranchId, BranchChanges Changes) : ICommand<Result>;
