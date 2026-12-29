using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CloseBranch;

/// <summary>Closes a branch for good, now. The person proves again who they are.</summary>
[Permission(BranchPermissions.Close), StepUp]
[VersionOf<Branch>]
internal sealed record CloseBranch(BranchId BranchId, ClosingReasonCode Reason) : ICommand<Result>;
