using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.WriteTranslation;

/// <summary>Writes the description of a branch in another language. No machine replaces it.</summary>
[Permission(BranchPermissions.Edit)]
[VersionOf<BranchProfile>]
internal sealed record WriteTranslation(BranchId BranchId, Locale Language, TranslatableText Translation)
    : ICommand<Result>;
