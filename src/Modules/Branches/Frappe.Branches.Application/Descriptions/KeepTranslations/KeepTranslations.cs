using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Descriptions.KeepTranslations;

/// <summary>Keeps what a machine made of the description of a branch on its own.</summary>
[System]
internal sealed record KeepTranslations(BranchId BranchId, IReadOnlyList<MachineTranslation> Translations)
    : ICommand<Result>;
