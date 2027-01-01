using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.DeleteBranch;

/// <summary>Takes away a branch that never worked. One that did is closed, and keeps its history.</summary>
[Permission(BranchPermissions.Create)]
[VersionOf<Branch>]
internal sealed record DeleteBranch(BranchId BranchId) : ICommand<Result>;
