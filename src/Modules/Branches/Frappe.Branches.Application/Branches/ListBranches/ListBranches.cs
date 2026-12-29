using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ListBranches;

/// <summary>The branches of the business by name: those that are closed for good, or the rest.</summary>
[Permission(BranchPermissions.View)]
internal sealed record ListBranches(PageRequest Page, bool AreClosedForGood)
    : IQuery<Result<CursorPage<BranchSummary>>>;
