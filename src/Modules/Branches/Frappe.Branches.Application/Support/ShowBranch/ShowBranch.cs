using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Support.ShowBranch;

/// <summary>
/// What support has to know of a branch: how it is, what has it closed now, and nothing of where a person lives.
/// </summary>
[System, Audited]
internal sealed record ShowBranch(BranchId BranchId) : IQuery<Result<BranchFile>>;
