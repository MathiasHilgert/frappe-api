using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.RelocateBranch;

/// <summary>Takes a branch that works to another place of its country. The person proves again who they are.</summary>
[Permission(BranchPermissions.Relocate), StepUp]
[VersionOf<Branch>]
internal sealed record RelocateBranch(BranchId BranchId, Address Address, LocalityCode Locality, bool ConfirmsDistance)
    : ICommand<Result>;
