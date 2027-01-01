using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Profiles.EditBranchProfile;

/// <summary>Changes what a branch tells of itself and how it is reached, all at once and only what is said.</summary>
[Permission(BranchPermissions.Edit)]
[VersionOf<BranchProfile>]
internal sealed record EditBranchProfile(BranchId BranchId, BranchProfileChanges Changes) : ICommand<Result>;
