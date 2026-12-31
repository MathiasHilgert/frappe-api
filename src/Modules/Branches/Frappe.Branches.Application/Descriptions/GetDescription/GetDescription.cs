using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.GetDescription;

/// <summary>
/// The description of a branch as it is written, and what there is of it in each language, for whoever edits it.
/// </summary>
[Permission(BranchPermissions.View)]
internal sealed record GetDescription(BranchId BranchId) : IQuery<Result<BranchDescriptionResponse>>;
