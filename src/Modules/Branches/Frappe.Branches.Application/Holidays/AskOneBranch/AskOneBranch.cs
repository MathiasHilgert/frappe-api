using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AskOneBranch;

/// <summary>
/// Asks a branch for the holidays that are near since something of its time changed: a period that closed one is gone,
/// a truck goes somewhere that day, or its last day was taken back. There are many ways to leave a day open, and one
/// place that looks at it.
/// </summary>
/// <param name="BranchId">The branch.</param>
[System]
internal sealed record AskOneBranch(BranchId BranchId) : ICommand<Result>;
