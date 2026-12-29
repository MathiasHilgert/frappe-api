using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.GetBranch;

/// <summary>A branch of the business, whole and in one call.</summary>
[Permission(BranchPermissions.View)]
internal sealed record GetBranch(BranchId BranchId) : IQuery<Result<BranchResponse>>;
