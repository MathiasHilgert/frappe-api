using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.GetOpening;

/// <summary>Whether a branch is open, now or at another moment.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="At">What a clock on its wall shows then; none for now.</param>
[Permission(BranchPermissions.View)]
internal sealed record GetOpening(BranchId BranchId, DateTime? At) : IQuery<Result<OpeningResponse>>;
