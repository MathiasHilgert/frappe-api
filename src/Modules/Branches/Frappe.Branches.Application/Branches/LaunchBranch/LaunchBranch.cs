using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.LaunchBranch;

/// <summary>Puts a branch in service, once it lacks nothing.</summary>
[Permission(BranchPermissions.Create)]
[VersionOf<Branch>]
internal sealed record LaunchBranch(BranchId BranchId) : ICommand<Result>;
