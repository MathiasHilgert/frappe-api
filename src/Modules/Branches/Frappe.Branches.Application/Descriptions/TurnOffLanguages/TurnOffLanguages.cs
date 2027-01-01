using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.TurnOffLanguages;

/// <summary>
/// Chooses the languages the description of a branch is not translated to, in place of the ones before.
/// </summary>
[Permission(BranchPermissions.Edit)]
[VersionOf<BranchProfile>]
internal sealed record TurnOffLanguages(BranchId BranchId, IReadOnlyList<Locale> TurnedOff) : ICommand<Result>;
