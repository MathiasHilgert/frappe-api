using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CreateBranch;

/// <summary>Starts a branch, in preparation: what follows from its type and from its city is put by itself.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Locality">Its city.</param>
/// <param name="Source">What it is made from.</param>
[Permission(BranchPermissions.Create)]
internal sealed record CreateBranch(BranchName Name, LocalityCode Locality, BranchSource Source)
    : ICommand<Result<BranchResponse>>;
