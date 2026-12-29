using Frappe.Branches.Contracts;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ListBranchSnapshots;

/// <summary>Another module reads the branches that work, to begin to follow them.</summary>
[System]
internal sealed record ListBranchSnapshots(BranchId? After, SnapshotLimit Limit) : IQuery<Result<BranchPage>>;
