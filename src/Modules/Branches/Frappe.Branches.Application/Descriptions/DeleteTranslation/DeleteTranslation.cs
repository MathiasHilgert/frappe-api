using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.DeleteTranslation;

/// <summary>Forgets a translation of the description of a branch, so a machine writes that language again.</summary>
[Permission(BranchPermissions.Edit)]
internal sealed record DeleteTranslation(BranchId BranchId, Locale Language) : ICommand<Result>;
