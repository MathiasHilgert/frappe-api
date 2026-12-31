using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SetLastDay;

/// <summary>
/// Says the last day a branch serves, after which it is closed for good. The person proves again who they are.
/// </summary>
[Permission(BranchPermissions.Close), StepUp]
internal sealed record SetLastDay(BranchId BranchId, DateOnly Date, ClosingReasonCode Reason) : ICommand<Result>;
