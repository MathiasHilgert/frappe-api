using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CreateBranch;

/// <summary>Starts a branch, in preparation: what follows from its type and from its city is put by itself.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Type">How it is set up; none when it is copied from another one, which brings it.</param>
/// <param name="Locality">Its city.</param>
/// <param name="CopyFrom">
/// Another branch of the business, to take its type, what it offers, its tags, its week with the one that comes next, and when its day
/// ends. If its address is hidden, so is the one of the new branch. Never its name, its address, its contact, its description, its
/// dates nor its history.
/// </param>
[Permission(BranchPermissions.Create)]
internal sealed record CreateBranch(BranchName Name, BranchTypeCode? Type, LocalityCode Locality, BranchId? CopyFrom)
    : ICommand<Result<BranchResponse>>;
