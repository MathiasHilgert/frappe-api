using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.PublishAddress;

/// <summary>
/// Shows everybody an address that was hidden, which may be a home. The person proves again who they are.
/// </summary>
[Permission(BranchPermissions.Relocate), StepUp]
internal sealed record PublishAddress(BranchId BranchId) : ICommand<Result>;
