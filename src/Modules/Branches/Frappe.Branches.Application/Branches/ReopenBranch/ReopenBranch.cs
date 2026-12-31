using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ReopenBranch;

/// <summary>
/// Takes a branch that is closed for good back to preparation. It comes back with another name when somebody has its
/// own.
/// </summary>
[Permission(BranchPermissions.Close)]
internal sealed record ReopenBranch(BranchId BranchId, BranchName? Name) : ICommand<Result>;
